using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Numerics;
using Moq;
using NUnit.Framework;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Descriptors;
using Pooshit.Ocelot.Entities.Operations.Expressions;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Fields;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tokens;
using Pooshit.Ocelot.Tokens.Values;

namespace Pooshit.Ocelot.Tests.Operations;

[TestFixture, Parallelizable]
public class DroppedTranslationTests {

    static string Render(Expression expression) {
        OperationPreparator preparator = new();
        CriteriaVisitor.GetCriteriaText(expression, EntityDescriptor.Create, new SQLiteInfo(), preparator);
        return preparator.GetOperation(TestData.CreateDatabaseAccess(), false).CommandText;
    }

    static TestCaseData Predicate(string name, Expression<Func<Sample, bool>> predicate, string expected) {
        return new TestCaseData(predicate, expected).SetArgDisplayNames(name);
    }

    static TestCaseData Value(string name, Expression<Func<Sample, object>> value, string expected) {
        return new TestCaseData(value, expected).SetArgDisplayNames(name);
    }

    static IEnumerable<TestCaseData> Calls {
        get {
            string captured = "a";

            yield return Predicate("Contains", r => r.Text.Contains("a"), "String.Contains");
            yield return Predicate("StartsWith", r => r.Text.StartsWith("x") == true, "String.StartsWith");
            yield return Predicate("Trim", r => r.Text.Trim() == "a", "String.Trim");
            yield return Predicate("IndexOf", r => r.Text.IndexOf("a") - 1 == -1, "String.IndexOf");
            yield return Predicate("InstanceReplace", r => r.Text.Replace("a", "b") == "b", "String.Replace");
            yield return Predicate("Equals", r => r.Text.Equals(captured), "String.Equals");
            yield return Predicate("IsNullOrEmpty", r => string.IsNullOrEmpty(r.Text), "String.IsNullOrEmpty");
            yield return Predicate("CapturedReceiver", r => captured.Contains(r.Text), "String.Contains");
            yield return Predicate("LengthOfDroppedCall", r => r.Text.Trim().Length == 3, "String.Trim");
            yield return Predicate("LengthOfTranslatedCall", r => r.Text.ToUpper().Length == 3, "String.ToUpper");
            yield return Value("StaticConcat", r => string.Concat(r.Text, "a"), "String.Concat");
            yield return Value("ArgumentOfAggregate", r => DB.Count(r.Text.Trim()), "String.Trim");
        }
    }

    static IEnumerable<TestCaseData> Conversions {
        get {
            int[] numbers = [1, 2];

            yield return Predicate("FractionToWhole", r => (int)r.Dbl == 1, "'Double' to 'Int32'");
            yield return Predicate("CheckedNarrowing", r => checked((int)r.Big) == 1, "'Int64' to 'Int32'");
            yield return Predicate("WholeNarrowing", r => (byte)r.Big == 3, "'Int64' to 'Byte'");
            yield return Predicate("SignToUnsigned", r => (uint)r.A == 1, "'Int32' to 'UInt32'");
            yield return Predicate("EnumNarrowing", r => (SampleKind)r.A == SampleKind.First, "'Int32' to 'SampleKind'");
            yield return Predicate("NullableNarrowing", r => (byte?)r.Maybe == 3, "'Int32' to 'Byte'");
            yield return Predicate("DoubleToFloat", r => (float)r.Dbl == 1.5f, "'Double' to 'Single'");
            yield return Predicate("NarrowedInCollection", r => numbers.Contains((int)r.Dbl), "'Double' to 'Int32'");
            yield return Value("NarrowedField", r => (int)r.Dbl, "'Double' to 'Int32'");
            yield return Value("UserDefinedOperator", r => (Ratio)r.A, "'Int32' to 'Ratio'");
            yield return Value("SingleToDecimal", r => (decimal)r.Flt, "'Single' to 'Decimal'");
        }
    }

    static IEnumerable<TestCaseData> Unchanged {
        get {
            double? noFraction = null;
            int? noWhole = null;
            double fraction = 2.5;

            yield return Value("Boxing", r => r.A, "[a]");
            yield return Predicate("WholeWidening", r => r.Big == r.A, "[big] = [a]");
            yield return Predicate("WholeToFraction", r => r.Dbl == r.A, "[dbl] = [a]");
            yield return Predicate("Nullable", r => r.Maybe == r.A, "[maybe] = [a]");
            yield return Predicate("NullableUnwrap", r => (int)r.Maybe == 3, "[maybe] = @1");
            yield return Predicate("Enum", r => r.Kind == SampleKind.Second, "[kind] = @1");
            yield return Predicate("ByteEnumBits", r => (r.Kind & SampleKind.First) == SampleKind.First, "( [kind] & @1 ) = @2");
            yield return Predicate("WholeDivision", r => r.A / r.B == 3, "[a] / [b] = @1");
            yield return Predicate("FractionalConstantDivisor", r => r.A / 2.0 == 3.5, "[a] / @1 = @2");
            yield return Predicate("FractionalColumnDivisor", r => r.A / r.Dbl == 3.5, "[a] / [dbl] = @1");
            yield return Predicate("DecimalColumnDividend", r => r.Dec / r.B == 1, "[dec] / [b] = @1");
            yield return Predicate("WidenedSumDividend", r => ((double)r.A + 0.5) / r.B == 1, "( [a] + @1 ) / [b] = @2");
            yield return Predicate("RoundedToWhole", r => (int)Math.Round(r.Dbl) == 1, "ROUND( [dbl] ) = @1");
            yield return Predicate("CeiledToWhole", r => (long)Math.Ceiling(r.Dbl) == 1, "CEIL( [dbl] ) = @1");
            yield return Predicate("SingleToDouble", r => r.Flt == r.Dbl, "[flt] = [dbl]");
            yield return Predicate("NullCapturedValueWithinRange", r => r.Maybe == (byte?)(int?)null, "[maybe] IS NULL");
            yield return Predicate("NullCapturedFractionToWhole", r => r.Maybe == (int?)noFraction, "[maybe] = NULL");
            yield return Predicate("NullCapturedWholeNarrowing", r => r.Maybe == (byte?)noWhole, "[maybe] = NULL");
            yield return Predicate("NarrowedCapturedWholeDivisor", r => r.A / (int)fraction == 3, "[a] / @1 = @2");
            yield return Value("FieldStub", r => DB.Property<Sample>(s => s.A, "t").Int64, "t.[a]");
            yield return Value("TypedStub", r => DB.Property<Sample>(s => s.A, "t").Type<int>(), "t.[a]");
        }
    }

    static string Render(Expression expression, IDBInfo dbinfo) {
        OperationPreparator preparator = new();
        CriteriaVisitor.GetCriteriaText(expression, EntityDescriptor.Create, dbinfo, preparator);
        return preparator.GetOperation(TestData.CreateDatabaseAccess(), false).CommandText;
    }

    static IEnumerable<TestCaseData> WithinRange {
        get {
            int mask = 255;
            SampleKind first = SampleKind.First;

            yield return Predicate("ByteOfMaskedInt", r => (byte)(r.A & 255) == 3, "( [a] & @1 ) = @2");
            yield return Predicate("ShortOfMaskedInt", r => (short)(r.A & 0xFF) == 3, "( [a] & @1 ) = @2");
            yield return Predicate("SByteOfMaskedInt", r => (sbyte)(r.A & 127) == 3, "( [a] & @1 ) = @2");
            yield return Predicate("IntOfMaskedLong", r => (int)(r.Big & 0xFFFF) == 3, "( [big] & @1 ) = @2");
            yield return Predicate("IntOfSignMaskedLong", r => (int)(r.Big & 0x7FFFFFFF) == 3, "( [big] & @1 ) = @2");
            yield return Predicate("CapturedMask", r => (int)(r.Big & mask) == 3, "( [big] & @1 ) = @2");
            yield return Predicate("ByteMaskedBeyondRange", r => (byte)(r.Tiny & 300) == 3, "( [tiny] & @1 ) = @2");
            yield return Predicate("ShortMaskedByNegativeValue", r => (short)(r.Small & -2) == 2, "( [small] & @1 ) = @2");
            yield return Predicate("ColumnComplement", r => (r.Kind & ~r.Mask) == SampleKind.First, "( [kind] & ( ~ [mask] ) ) = @1");
            yield return Predicate("ParameterComplement", r => (r.Kind & ~DBParameter<SampleKind>.Value) == SampleKind.First, "( [kind] & ( ~ @2 ) ) = @1");
            yield return Predicate("CapturedComplement", r => (r.Kind & ~first) == SampleKind.Second, "( [kind] & @1 ) = @2");
            yield return Predicate("ExclusiveFlags", r => (r.Kind ^ first) == SampleKind.Second, "( [kind] ^ @1 ) = @2");
            yield return Predicate("ComplementBeforeMask", r => (~r.Mask & r.Kind) == SampleKind.First, "( ~ [mask] & [kind] ) = @1");
            yield return Predicate("IntOfWidenedComplement", r => (int)~(long)r.A == -8, "~ [a] = @1");
        }
    }

    static IEnumerable<TestCaseData> LeavingRange {
        get {
            int negative = -2;

            yield return Predicate("SByteMaskedByNegativeValue", r => ((sbyte)r.A & negative) == 0, "'Int32' to 'SByte'");
            yield return Predicate("CheckedNarrowingMask", r => (r.Tiny & checked((byte)r.A)) == 0, "'Int32' to 'Byte'");
            yield return Predicate("FractionNarrowingMask", r => (r.Tiny & (byte)r.Dbl) == 0, "'Double' to 'Byte'");
            yield return Predicate("SByteOfNegativeMask", r => (sbyte)(r.A & -1) == 3, "'Int32' to 'SByte'");
            yield return Predicate("ByteOfLong", r => (byte)r.Big == 3, "'Int64' to 'Byte'");
            yield return Predicate("SByteOfByte", r => (sbyte)r.Tiny == 3, "'Byte' to 'SByte'");
            yield return Predicate("FlagsWithNumber", r => (SampleKind)((int)r.Kind | r.A) == SampleKind.First, "'Int32' to 'SampleKind'");
            yield return Predicate("ByteOfMaskedBeyondRange", r => (byte)(r.A & 300) == 3, "'Int32' to 'Byte'");
            yield return Predicate("ByteOfCombined", r => (byte)(r.A | 3) == 3, "'Int32' to 'Byte'");
            yield return Predicate("ComplementMaskedByComplement", r => (~r.Kind & ~r.Mask) == SampleKind.First, "'Int32' to 'SampleKind'");
            yield return Value("ComplementedFlags", r => (SampleKind)~r.Kind, "'Int32' to 'SampleKind'");
            yield return Predicate("CombinedWithComplement", r => (r.Kind | ~r.Mask) == SampleKind.First, "'Int32' to 'SampleKind'");
        }
    }

    static IEnumerable<TestCaseData> Fractionless {
        get {
            int digits = 0;
            double whole = 2.0;

            yield return Predicate("SumOfRounding", r => (int)(Math.Floor(r.Dbl) + 1) == 2, "FLOOR( [dbl] ) + @1 = @2");
            yield return Predicate("NegatedRounding", r => (int)-Math.Floor(r.Dbl) == 2, "- FLOOR( [dbl] ) = @1");
            yield return Predicate("AbsoluteRounding", r => (int)Math.Abs(Math.Floor(r.Dbl)) == 2, "ABS( FLOOR( [dbl] ) ) = @1");
            yield return Predicate("RoundToNoDigits", r => (int)Math.Round(r.Dbl, 0) == 2, "ROUND( [dbl] , @1 ) = @2");
            yield return Predicate("RoundToCapturedNoDigits", r => (int)Math.Round(r.Dbl, digits) == 2, "ROUND( [dbl] , @1 ) = @2");
            yield return Predicate("RoundingThroughDouble", r => (int)(double)Math.Floor(r.Dec) == 1, "FLOOR( [dec] ) = @1");
            yield return Predicate("CapturedWholeSummand", r => (int)(Math.Floor(r.Dbl) + whole) == 2, "FLOOR( [dbl] ) + @1 = @2");
        }
    }

    static IEnumerable<TestCaseData> FractionalOperands {
        get {
            int digits = 1;
            double half = 0.5;

            yield return Predicate("RoundToDigits", r => (int)Math.Round(r.Dbl, 1) == 2, "'Double' to 'Int32'");
            yield return Predicate("RoundToCapturedDigits", r => (int)Math.Round(r.Dbl, digits) == 2, "'Double' to 'Int32'");
            yield return Predicate("RoundWithMidpoint", r => (int)Math.Round(r.Dbl, MidpointRounding.AwayFromZero) == 2, "'Double' to 'Int32'");
            yield return Predicate("RoundingPlusFraction", r => (int)(Math.Floor(r.Dbl) + 0.5) == 2, "'Double' to 'Int32'");
            yield return Predicate("RoundingTimesCapturedFraction", r => (int)(Math.Floor(r.Dbl) * half) == 2, "'Double' to 'Int32'");
            yield return Predicate("QuotientOfRounding", r => (int)(Math.Floor(r.Dbl) / 2.0) == 2, "'Double' to 'Int32'");
            yield return Predicate("AbsoluteOfFraction", r => (int)Math.Abs(r.Dbl) == 2, "'Double' to 'Int32'");
        }
    }

    static IEnumerable<TestCaseData> DecimalWithDouble {
        get {
            double fraction = 1.5;
            decimal exact = 1.5m;

            yield return Predicate("DecimalColumn", r => (double)r.Dec == 1.5, "[dec] = @1");
            yield return Predicate("DoubleColumn", r => (decimal)r.Dbl == 1.5m, "[dbl] = @1");
            yield return Predicate("Product", r => (double)r.Dec * r.Dbl > 2.0, "[dec] * [dbl] > @1");
            yield return Predicate("CapturedDecimal", r => r.Dbl == (double)exact, "[dbl] = @1");
            yield return Predicate("CapturedDouble", r => r.Dec == (decimal)fraction, "[dec] = @1");
        }
    }

    static IEnumerable<TestCaseData> WholeOnSqlite {
        get {
            int divisor = 2;
            double fraction = 2.5;
            BigInteger huge = 2;

            yield return Predicate("PlainOperands", r => (double)r.A / r.B == 3.5, "integer division");
            yield return Predicate("BothWidened", r => (double)r.A / (double)r.B == 3.5, "integer division");
            yield return Predicate("WidenedDivisor", r => r.A / (double)r.B == 3.5, "integer division");
            yield return Predicate("CapturedDivisor", r => r.A / (double)divisor == 3.5, "integer division");
            yield return Predicate("NarrowedCapturedDivisor", r => (double)r.A / (int)fraction == 3.5, "integer division");
            yield return Predicate("ComputedCapturedDivisor", r => (double)r.A / int.Parse("2") == 3.5, "integer division");
            yield return Predicate("DecimalDividend", r => (decimal)r.A / r.B == 3.5m, "integer division");
            yield return Predicate("ProductDividend", r => (double)r.A * r.B / r.Big == 1.0, "integer division");
            yield return Predicate("NegatedDividend", r => -(double)r.A / r.B == -3.5, "integer division");
            yield return Predicate("ParameterDivisor", r => (double)r.A / DBParameter.Int32 == 3.5, "integer division");
            yield return Predicate("IndexedParameterData", r => (double)r.A / DBParameter<int>.Index(1).Data == 3.5, "integer division");
            yield return Predicate("TypedIndexedParameter", r => (double)r.A / DBParameter<int>.Index(1).Type<int>() == 3.5, "integer division");
            yield return Value("MaxOfWidened", r => DBFunction.Max((double)r.A) / r.B, "integer division");
            yield return Value("SumOfLong", r => (double)DBFunction.Sum(r.Big) / DBFunction.Count(), "integer division");
            yield return Value("FloorOfWidened", r => Math.Floor((double)r.A) / r.B, "integer division");
            yield return Value("AbsOfWidened", r => Math.Abs((double)r.A) / r.B, "integer division");
            yield return Value("DatabaseSumStub", r => DB.Sum(r.A).Double / DB.Count().Int64, "integer division");
            yield return Value("PropertyStub", r => (double)DB.Property<Sample>(s => s.A).Int32 / r.B, "integer division");
            yield return Value("TypedProperty", r => (double)DB.Property<Sample>(s => s.A).Type<int>() / r.B, "integer division");
            yield return Value("NullableSumValue", r => (double)DBFunction.Sum(r.MaybeBig).Value / DBFunction.Count(), "integer division");
            yield return Value("BigIntegerColumn", r => (decimal)r.Huge / r.B, "integer division");
            yield return Value("CapturedBigInteger", r => (decimal)r.A / (decimal)huge, "integer division");
            yield return Value("MaxOfBigInteger", r => (decimal)DBFunction.Max(r.Huge) / DBFunction.Count(), "integer division");
            yield return Value("BigIntegerParameter", r => (decimal)r.A / (decimal)DBParameter<BigInteger>.Value, "integer division");
        }
    }

    static IEnumerable<TestCaseData> WholeOnPostgres {
        get {
            yield return Predicate("PlainOperands", r => (double)r.A / r.B == 3.5, "integer division");
            yield return Value("SumOfInt", r => (double)DBFunction.Sum(r.A) / DBFunction.Count(), "integer division");
            yield return Value("DatabaseSumOfProperty", r => DB.Sum(DB.Property<Sample>(s => s.A)).Double / DB.Count().Int64, "integer division");
            yield return Value("DatabaseSumOfStub", r => DB.Sum(DB.Property<Sample>(s => s.A).Int64).Double / DB.Count().Int64, "integer division");
            yield return Value("MaxOfLong", r => (double)DBFunction.Max(r.Big) / r.A, "integer division");
            yield return Value("AbsOfWidened", r => Math.Abs((double)r.A) / r.B, "integer division");
        }
    }

    static IEnumerable<TestCaseData> FractionalOnPostgres {
        get {
            BigInteger huge = 2;
            BigInteger? optional = 2;
            double fraction = 2.5;

            yield return Value("BigIntegerColumn", r => (decimal)r.Huge / r.B, "\"huge\" / \"b\"");
            yield return Value("BigIntegerNarrowedToLong", r => (decimal)r.A / (long)huge, "\"a\" / @1");
            yield return Value("CapturedBigInteger", r => (decimal)r.A / (decimal)huge, "\"a\" / @1");
            yield return Value("CapturedNullableBigInteger", r => (decimal)r.A / (decimal)optional, "\"a\" / @1");
            yield return Value("FractionToBigInteger", r => (decimal)r.A / (decimal)(BigInteger)fraction, "\"a\" / @1");
            yield return Value("BigIntegerParameter", r => (decimal)r.A / (decimal)DBParameter<BigInteger>.Value, "\"a\" / @1");
            yield return Value("MaxOfBigInteger", r => (decimal)DBFunction.Max(r.Huge) / DBFunction.Count(), "max( \"huge\" ) / count( * )");
            yield return Value("BigIntegerProperty", r => (decimal)DB.Property<Sample>(s => s.Huge).Type<BigInteger>() / r.B, "\"huge\" / \"b\"");
            yield return Value("SumOfLong", r => (double)DBFunction.Sum(r.Big) / DBFunction.Sum(r.A), "sum( \"big\" ) / sum( \"a\" )");
            yield return Value("DatabaseSumOfLongProperty", r => DB.Sum(DB.Property<Sample>(s => s.Big)).Double / DB.Count().Int64, "SUM( \"big\" ) / COUNT(*)");
            yield return Value("FloorOfWidened", r => Math.Floor((double)r.A) / r.B, "FLOOR( \"a\" ) / \"b\"");
            yield return Value("CeilingOfWidened", r => Math.Ceiling((double)r.A) / r.B, "CEIL( \"a\" ) / \"b\"");
            yield return Value("CoalescedSum", r => (double)DB.Coalesce(DB.Sum(r.Big), DB.Constant(0)).Int64 / DB.Count().Int64, "COALESCE( SUM( \"big\" ) , @1 ) / COUNT(*)");
        }
    }

    static IEnumerable<TestCaseData> Unproven {
        get {
            yield return Value("Round", r => Math.Round((double)r.A) / r.B, "ROUND( [a] ) / [b]");
            yield return Value("Average", r => (double)DBFunction.Average(r.A) / DBFunction.Count(), "avg( [a] ) / count( * )");
            yield return Value("Total", r => (double)DBFunction.Total(r.A) / DBFunction.Count(), "total( [a] ) / count( * )");
            yield return Value("DatabaseAverage", r => (double)DB.Avg(r.A).Int64 / DB.Count().Int64, "AVG( [a] ) / COUNT(*)");
            yield return Value("WholeAverage", r => DBFunction.Average(r.A) / DBFunction.Count(), "avg( [a] ) / count( * )");
        }
    }

    [TestCaseSource(nameof(WithinRange))]
    [Parallelizable]
    public void GetCriteriaText_ConversionWithinRange_RendersSql(LambdaExpression expression, string sql) {
        Assert.That(Render(expression), Is.EqualTo(sql));
    }

    [TestCaseSource(nameof(LeavingRange))]
    [Parallelizable]
    public void GetCriteriaText_ConversionLeavingRange_Throws(LambdaExpression expression, string message) {
        Assert.That(() => Render(expression), Throws.TypeOf<NotSupportedException>().With.Message.Contains(message));
    }

    [TestCaseSource(nameof(Fractionless))]
    [Parallelizable]
    public void GetCriteriaText_FractionlessOperand_RendersSql(LambdaExpression expression, string sql) {
        Assert.That(Render(expression), Is.EqualTo(sql));
    }

    [TestCaseSource(nameof(FractionalOperands))]
    [Parallelizable]
    public void GetCriteriaText_FractionalOperand_Throws(LambdaExpression expression, string message) {
        Assert.That(() => Render(expression), Throws.TypeOf<NotSupportedException>().With.Message.Contains(message));
    }

    [TestCaseSource(nameof(DecimalWithDouble))]
    [Parallelizable]
    public void GetCriteriaText_DecimalWithDouble_RendersSql(LambdaExpression expression, string sql) {
        Assert.That(Render(expression), Is.EqualTo(sql));
    }

    [Test, Parallelizable]
    public void GetCriteriaText_NullableCallResultValue_RendersSql() {
        Expression<Func<Sample, bool>> predicate = r => DBFunction.Max(r.Maybe).Value > 6;

        Assert.That(Render(predicate), Is.EqualTo("max( [maybe] ) > @1"));
    }

    [Test, Parallelizable]
    public void GetCriteriaText_NullableCallResultHasValue_Throws() {
        Expression<Func<Sample, bool>> predicate = r => DBFunction.Max(r.Maybe).HasValue;

        Assert.That(() => Render(predicate), Throws.TypeOf<NotImplementedException>().With.Message.Contains("HasValue"));
    }

    [TestCaseSource(nameof(WholeOnSqlite))]
    [Parallelizable]
    public void GetCriteriaText_WholeDivisionOnSqlite_Throws(LambdaExpression expression, string message) {
        Assert.That(() => Render(expression), Throws.TypeOf<NotSupportedException>().With.Message.Contains(message));
    }

    [TestCaseSource(nameof(WholeOnPostgres))]
    [Parallelizable]
    public void GetCriteriaText_WholeDivisionOnPostgres_Throws(LambdaExpression expression, string message) {
        Assert.That(() => Render(expression, new PostgreInfo()), Throws.TypeOf<NotSupportedException>().With.Message.Contains(message));
    }

    [TestCaseSource(nameof(FractionalOnPostgres))]
    [Parallelizable]
    public void GetCriteriaText_FractionalDivisionOnPostgres_RendersSql(LambdaExpression expression, string sql) {
        Assert.That(Render(expression, new PostgreInfo()), Is.EqualTo(sql));
    }

    [Test, Parallelizable]
    public void GetCriteriaText_DivisionOnMySql_RendersSql() {
        Expression<Func<Sample, bool>> predicate = r => (double)r.A / r.B == 3.5;

        Assert.That(Render(predicate, new MySQLInfo()), Is.EqualTo("`a` / `b` = @1"));
    }

    [Test, Parallelizable]
    public void GetCriteriaText_WholeDivisionOnForeignDialect_Throws() {
        Expression<Func<Sample, bool>> predicate = r => (double)r.A / r.B == 3.5;

        Assert.That(() => Render(predicate, new Mock<IDBInfo>().Object), Throws.TypeOf<NotSupportedException>().With.Message.Contains("integer division"));
    }

    [TestCaseSource(nameof(Unproven))]
    [Parallelizable]
    public void GetCriteriaText_UnprovenDivision_RendersSql(LambdaExpression expression, string sql) {
        Assert.That(Render(expression), Is.EqualTo(sql));
    }

    [Test, Parallelizable]
    public void GetCriteriaText_TruncatedDividend_Throws([Values(typeof(SQLiteInfo), typeof(PostgreInfo), typeof(MySQLInfo), typeof(MsSqlInfo))] Type dialect) {
        Expression<Func<Sample, bool>> predicate = r => ((int)Math.Floor(r.Dbl) + 1) / r.B == 1;

        Assert.That(() => Render(predicate, (IDBInfo)Activator.CreateInstance(dialect)), Throws.TypeOf<NotSupportedException>().With.Message.Contains("fractional division"));
    }

    static IEnumerable<TestCaseData> TruncatedDivisions {
        get {
            yield return Predicate("WholeColumnDivisor", r => (BigInteger)Math.Floor(r.Dbl) / r.B == 1, "fractional division");
            yield return Predicate("WholeValueDivisor", r => (BigInteger)Math.Floor(r.Dbl) / 2 == 1, "fractional division");
            yield return Predicate("TruncatedDivisor", r => r.A / (BigInteger)Math.Ceiling(r.Dbl) == 3, "fractional division");
            yield return Predicate("NullableBigInteger", r => (BigInteger?)Math.Floor(r.Dbl) / 2 == 1, "fractional division");
            yield return Predicate("SingleToBigInteger", r => (BigInteger)MathF.Floor(r.Flt) / 2 == 1, "fractional division");
            yield return Predicate("DecimalToBigInteger", r => (BigInteger)Math.Floor(r.Dec) / 2 == 1, "fractional division");
            yield return Predicate("DecimalToLong", r => (long)Math.Floor(r.Dec) / 2 == 1, "fractional division");
            yield return Predicate("ThroughWholeCasts", r => (long)(BigInteger)Math.Floor(r.Dbl) / 2 == 1, "fractional division");
            yield return Predicate("ToCharacter", r => (char)Math.Floor(r.Dbl) / 2 == 1, "fractional division");
            yield return Predicate("ToEnum", r => (int)(SampleKind)Math.Floor(r.Dbl) / 2 == 1, "fractional division");
        }
    }

    [TestCaseSource(nameof(TruncatedDivisions))]
    [Parallelizable]
    public void GetCriteriaText_TruncationBeforeWholeDivision_Throws(LambdaExpression expression, string message) {
        foreach(IDBInfo dbinfo in new IDBInfo[] { new SQLiteInfo(), new PostgreInfo() })
            Assert.That(() => Render(expression, dbinfo), Throws.TypeOf<NotSupportedException>().With.Message.Contains(message), dbinfo.GetType().Name);
    }

    [Test, Parallelizable]
    public void GetCriteriaText_TruncatedDivisor_Throws() {
        Expression<Func<Sample, bool>> predicate = r => r.A / (int)Math.Ceiling(r.Dbl) == 3;

        Assert.That(() => Render(predicate), Throws.TypeOf<NotSupportedException>().With.Message.Contains("fractional division"));
    }

    [Test, Parallelizable]
    public void GetCriteriaText_NarrowedBigIntegerDivisorOnPostgres_Throws() {
        BigInteger huge = 2;
        Expression<Func<Sample, bool>> predicate = r => r.A / (long)huge == 3;

        Assert.That(() => Render(predicate, new PostgreInfo()), Throws.TypeOf<NotSupportedException>().With.Message.Contains("convert a captured value before building the expression"));
        Assert.That(Render(predicate), Is.EqualTo("[a] / @1 = @2"));
    }

    [Test, Parallelizable]
    public void GetCriteriaText_ConvertedCapturedDivisorOnPostgres_RendersSql() {
        BigInteger huge = 2;
        long divisor = (long)huge;
        Expression<Func<Sample, bool>> predicate = r => r.A / divisor == 3;

        Assert.That(Render(predicate, new PostgreInfo()), Is.EqualTo("\"a\" / @1 = @2"));
    }

    [Test, Parallelizable]
    public void GetCriteriaText_TruncatedDividendOfWholeColumnOnPostgres_Throws() {
        Expression<Func<Sample, bool>> predicate = r => (int)Math.Floor((double)r.A) / r.B == 3;

        Assert.That(() => Render(predicate, new PostgreInfo()), Throws.TypeOf<NotSupportedException>().With.Message.Contains("fractional division"));
        Assert.That(Render(predicate), Is.EqualTo("FLOOR( [a] ) / [b] = @1"));
    }

    [TestCaseSource(nameof(Calls))]
    [Parallelizable]
    public void GetCriteriaText_CallWithoutTranslation_ThrowsNamingTheCall(LambdaExpression expression, string call) {
        Assert.That(() => Render(expression), Throws.TypeOf<NotImplementedException>().With.Message.Contains(call));
    }

    [TestCaseSource(nameof(Conversions))]
    [Parallelizable]
    public void GetCriteriaText_ConversionChangingResult_Throws(LambdaExpression expression, string message) {
        Assert.That(() => Render(expression), Throws.TypeOf<NotSupportedException>().With.Message.Contains(message));
    }

    [TestCaseSource(nameof(Unchanged))]
    [Parallelizable]
    public void GetCriteriaText_TranslatableExpression_RendersSql(LambdaExpression expression, string sql) {
        Assert.That(Render(expression), Is.EqualTo(sql));
    }

    static TestCaseData Position(string name, Action<IEntityManager> prepare) {
        return new TestCaseData(prepare).SetArgDisplayNames(name);
    }

    static IEnumerable<TestCaseData> Positions {
        get {
            yield return Position("Where", e => e.Load<Sample>().Where(r => r.Text.Trim() == "a").Prepare());
            yield return Position("Having", e => e.Load<Sample>(r => r.A).GroupBy(r => r.A).Having(r => r.Text.Trim() == "a").Prepare());
            yield return Position("Join", e => e.Load<Sample>().Join(e.Load<Sample>(), r => r.Text.Trim() == "a", "o").Prepare());
            yield return Position("LeftJoin", e => e.Load<Sample>().LeftJoin(e.Load<Sample>(), r => r.Text.Trim() == "a", "o").Prepare());
            yield return Position("SelectedField", e => e.Load<Sample>(r => r.Text.Trim()).Prepare());
            yield return Position("OrderBy", e => e.Load<Sample>().OrderBy(r => r.Text.Trim()).Prepare());
            yield return Position("GroupBy", e => e.Load<Sample>(r => r.A).GroupBy(r => r.Text.Trim()).Prepare());
            yield return Position("PredicateToken", e => e.Load<Sample>().Where(r => DB.Predicate<Sample>(s => s.Text.Trim() == "a").Bool).Prepare());
            yield return Position("PropertyToken", e => e.Load(DB.Property<Sample>(s => s.Text.Trim())).Prepare());
            yield return Position("Setter", e => e.Update<Sample>().Set(r => r.Text == r.Text.Trim()).Prepare());
            yield return Position("UpdateWhere", e => e.Update<Sample>().Set(r => r.A == 1).Where(r => r.Text.Trim() == "a").Prepare());
            yield return Position("DeleteWhere", e => e.Delete<Sample>().Where(r => r.Text.Trim() == "a").Prepare());
        }
    }

    [TestCaseSource(nameof(Positions))]
    [Parallelizable]
    public void Prepare_DroppedCallInAnyPosition_Throws(Action<IEntityManager> prepare) {
        IEntityManager entitymanager = TestData.CreateEntityManager();

        Assert.That(() => prepare(entitymanager), Throws.TypeOf<NotImplementedException>().With.Message.Contains("String.Trim"));
    }

    static TestCaseData Setter(string name, Expression<Func<Sample, bool>> setter, string message) {
        return new TestCaseData(setter, message).SetArgDisplayNames(name);
    }

    static IEnumerable<TestCaseData> Setters {
        get {
            yield return Setter("NarrowedColumn", r => r.A == (int)r.Dbl, "'Double' to 'Int32'");
            yield return Setter("NarrowedSum", r => r.Kind == (SampleKind)(r.A + 1), "'Int32' to 'SampleKind'");
            yield return Setter("WidenedDividend", r => r.Dbl == (double)r.A / r.B, "integer division");
        }
    }

    [TestCaseSource(nameof(Setters))]
    [Parallelizable]
    public void Prepare_SetterConversionChangingResult_Throws(Expression<Func<Sample, bool>> setter, string message) {
        IEntityManager entitymanager = TestData.CreateEntityManager();

        Assert.That(() => entitymanager.Update<Sample>().Set(setter).Prepare(), Throws.TypeOf<NotSupportedException>().With.Message.Contains(message));
    }

    [Test, Parallelizable]
    public void GetCriteriaText_PropertyOfCapturedCallResult_BindsProperty() {
        DateTime start = new(2020, 1, 1);
        OperationPreparator preparator = new();

        CriteriaVisitor.GetCriteriaText((Expression<Func<Sample, bool>>)(r => r.A == start.AddYears(1).Year), EntityDescriptor.Create, new SQLiteInfo(), preparator);

        PreparedOperation operation = preparator.GetOperation(TestData.CreateDatabaseAccess(), false);
        Assert.That(operation.CommandText, Is.EqualTo("[a] = @1"));
        Assert.That(operation.ConstantParameters, Is.EqualTo(new object[] { 2021 }));
    }

    static TestCaseData ColumnCall(string name, Expression<Func<Sample, bool>> predicate, string call) {
        return new TestCaseData(predicate, call).SetArgDisplayNames(name);
    }

    static IEnumerable<TestCaseData> ColumnsIntoClientCalls {
        get {
            int number = 7;

            yield return ColumnCall("StaticEquals", r => object.Equals(r.A, 7), "Equals(");
            yield return ColumnCall("NegatedEquals", r => !object.Equals(r.A, 7), "Equals(");
            yield return ColumnCall("TwoColumns", r => object.Equals(r.A, r.B), "Equals(");
            yield return ColumnCall("InstanceEqualsBoxed", r => r.A.Equals((object)7), "r.A.Equals(");
            yield return ColumnCall("InstanceEquals", r => r.A.Equals(7), "r.A.Equals(");
            yield return ColumnCall("ReferenceColumn", r => object.Equals(r.Text, "x"), "Equals(");
            yield return ColumnCall("FrameworkBoxed", r => r.Text == Convert.ToString((object)r.A), "ToString(");
            yield return ColumnCall("FrameworkNotEqual", r => r.Text != Convert.ToString((object)r.A), "ToString(");
            yield return ColumnCall("FrameworkTyped", r => r.Text == Convert.ToString(r.A), "ToString(");
            yield return ColumnCall("ReferenceArgument", r => r.Text == ClientCalls.Format(r.Text), "Format(");
            yield return ColumnCall("BoxedColumn", r => r.Text == ClientCalls.Format(r.A), "Format(");
            yield return ColumnCall("BoxedColumnSum", r => r.Text == ClientCalls.Format(r.A + r.B), "Format(");
            yield return ColumnCall("TypedColumn", r => r.A == ClientCalls.Twice(r.A), "Twice(");
            yield return ColumnCall("TypedWidening", r => r.A == ClientCalls.Half(r.A), "Half(");
            yield return ColumnCall("IsNull", r => r.A > 0 == ClientCalls.IsNull(r.A), "IsNull(");
            yield return ColumnCall("ParameterArray", r => r.Text == ClientCalls.Join(r.A, r.B), "Join(");
            yield return ColumnCall("TypedNegation", r => r.A == ClientCalls.Twice(-r.A), "Twice(");
            yield return ColumnCall("BoxedNegation", r => r.Text == ClientCalls.Format(-r.A), "Format(");
            yield return ColumnCall("RightOfOr", r => r.A == 7 || object.Equals(r.B, 7), "Equals(");
            yield return ColumnCall("LeftOfAnd", r => object.Equals(r.A, number) && r.A > 0, "Equals(");
            yield return ColumnCall("BoxedCallTarget", r => r.Text == ((object)r.A).ToString(), "ToString()");
            yield return ColumnCall("MemberOfToken", r => ClientCalls.Format(DB.Constant(r.A).Int32) == "7", "Format(");
            yield return ColumnCall("ForwardingHelper", r => ClientCalls.Token(r.A).Int32 == 7, "Token(");
            yield return ColumnCall("Constructor", r => (object)r.Text == new ClientLabel(r.A), "new ClientLabel(");
            yield return ColumnCall("OwnLambdaParameterWithColumn", r => r.Text == ClientCalls.Format(new[] { 1, 2 }.Count(x => x > r.A)), "Format(");
            yield return ColumnCall("DatabaseFunction", r => r.Text == ClientCalls.Format(DBFunction.Count()), "database expression");
        }
    }

    [TestCaseSource(nameof(ColumnsIntoClientCalls))]
    [Parallelizable]
    public void Prepare_ColumnIntoClientCall_Throws(Expression<Func<Sample, bool>> predicate, string call) {
        IEntityManager entitymanager = TestData.CreateEntityManager();

        Assert.That(() => entitymanager.Load<Sample>().Where(predicate).Prepare(), Throws.TypeOf<NotImplementedException>().With.Message.Contains(call));
    }

    [Test, Parallelizable]
    public void Prepare_ColumnIntoClientCallOfSelectedField_Throws() {
        IEntityManager entitymanager = TestData.CreateEntityManager();

        Assert.That(() => entitymanager.Load<Sample>(r => ClientCalls.Format(r.A)).Prepare(), Throws.TypeOf<NotImplementedException>().With.Message.Contains("Format("));
    }

    static TestCaseData Refused(string name, Expression<Func<Sample, bool>> predicate, Type exception) {
        return new TestCaseData(predicate, exception).SetArgDisplayNames(name);
    }

    static IEnumerable<TestCaseData> RefusedTokenArguments {
        get {
            yield return Refused("NarrowedColumn", r => DB.Constant((int)r.Dbl).Int32 == 7, typeof(NotSupportedException));
            yield return Refused("CheckedNegationOfColumn", r => DB.Constant(checked(-r.A)).Int32 == -7, typeof(InvalidOperationException));
        }
    }

    [TestCaseSource(nameof(RefusedTokenArguments))]
    [Parallelizable]
    public void Prepare_TokenFactoryArgumentChangingColumn_Throws(Expression<Func<Sample, bool>> predicate, Type exception) {
        IEntityManager entitymanager = TestData.CreateEntityManager();

        Assert.That(() => entitymanager.Load<Sample>().Where(predicate).Prepare(), Throws.TypeOf(exception));
    }

    static TestCaseData Token(string name, Expression<Func<Sample, bool>> predicate, string expected, params object[] parameters) {
        return new TestCaseData(predicate, expected, parameters).SetArgDisplayNames(name);
    }

    static IEnumerable<TestCaseData> Tokens {
        get {
            int number = 7;
            char code = '\u0007';
            object text = "x";
            object row = new Sample { A = 7 };

            yield return Token("PropertyThroughCastOnColumn", r => ((ISampleRow)r).A == 7, "[a] = @1", 7);
            yield return Token("PropertyThroughCastOnValue", r => r.A == ((ISampleRow)row).A, "[a] = @1", 7);
            yield return Token("ColumnSum", r => DB.Constant(r.A + 1).Int32 == 8, "[a] + @1 = @2", 1, 8);
            yield return Token("ColumnNegation", r => DB.Constant(-r.A).Int32 == -7, "- [a] = @1", -7);
            yield return Token("ColumnTuple", r => DB.Tuple(r.A, r.B) == DB.Tuple(number, 2), "( [a] , [b] ) = ( @1 , @2 )", 7, 2);
            yield return Token("AsCastOfText", r => r.Text == DB.Constant(text as string).String, "[text] = @1", "x");
            yield return Token("CharacterAsNumber", r => r.A == DB.Constant((int)code).Int32, "[a] = @1", 7);
            yield return Token("AsUpcastOfTextColumn", r => DB.Constant(r.Text as object).String == "x", "[text] = @1", "x");
            yield return Token("AsInterfaceOfTextColumn", r => DB.Constant(r.Text as IComparable).String == "x", "[text] = @1", "x");
            yield return Token("AsBoxingOfNumberColumn", r => DB.Constant(r.A as object).Int32 == 7, "[a] = @1", 7);
            yield return Token("AsUpcastInTuple", r => DB.Tuple(r.Text as object, r.A) == DB.Tuple("x", 0), "( [text] , [a] ) = ( @1 , @2 )", "x", 0);
            yield return Token("AsInterfaceOfNullableColumn", r => DB.Constant(r.Maybe as IComparable).Int32 == 7, "[maybe] = @1", 7);
            yield return Token("AsGenericInterfaceOfNullableColumn", r => DB.Constant(r.Maybe as IComparable<int>).Int32 == 7, "[maybe] = @1", 7);
            yield return Token("AsFormattableOfNullableColumnInTuple", r => DB.Tuple(r.Maybe as IFormattable) == DB.Tuple(7), "( [maybe] ) = ( @1 )", 7);
            yield return Token("AsStringBehindObjectCast", r => DB.Constant(((object)r.Text) as string).String == "x", "[text] = @1", "x");
            yield return Token("AsInterfaceBehindObjectCast", r => DB.Constant(((object)r.Text) as IComparable).String == "x", "[text] = @1", "x");
            yield return Token("AsStringBehindInterfaceCast", r => DB.Constant(((IComparable)r.Text) as string).String == "x", "[text] = @1", "x");
            yield return Token("AsInterfaceBehindBoxing", r => DB.Constant(((object)r.A) as IComparable).Int32 == 7, "[a] = @1", 7);
            yield return Token("AsStringBehindObjectCastInTuple", r => DB.Tuple(((object)r.Text) as string, r.A) == DB.Tuple("x", 0), "( [text] , [a] ) = ( @1 , @2 )", "x", 0);
            yield return Token("AsTokenOfCastColumn", r => DB.Tuple(DB.Cast(r.A, CastType.Integer) as ISqlToken) == DB.Tuple(7), "( CAST( [a] AS INTEGER) ) = ( @1 )", 7);
            yield return Token("AsStringOfTokenValue", r => DB.Constant(DB.Constant((object)r.Text).Value as string).String == "x", "[text] = @1", "x");
            yield return Token("ColumnComplement", r => DB.Constant(~r.A).Int32 == -8, "~ [a] = @1", -8);
            yield return Token("NestedClientCall", r => r.Text == DB.Constant(ClientCalls.Format(number)).String, "[text] = @1", "7");
            yield return Token("HelperBuildingToken", r => r.A == ClientCalls.Token(number).Int32, "[a] = @1", 7);
            yield return Token("PropertyTokenIntoHelper", r => ClientCalls.Wrap(DB.Property<Sample>(s => s.A)).Int32 == 7, "COALESCE ( [a] , @1 ) = @2", 0, 7);
            yield return Token("TokenArrayIntoHelper", r => ClientCalls.First(DB.Property<Sample>(s => s.A), DB.Constant(number)).Int32 == 7, "COALESCE ( [a] , @1 ) = @2", 0, 7);
            yield return Token("SelectorIntoHelper", r => ClientCalls.Select(s => s.A).Int32 == 7, "[a] = @1", 7);
            yield return Token("SelectorUsingTokenIntoHelper", r => ClientCalls.Select(s => DB.Property<Sample>(p => p.A).Int32).Int32 == 7, "[a] = @1", 7);
            yield return Token("StaticTokenIntoHelper", r => r.Text == ClientCalls.TypeName(DB.All).String, "[text] = @1", "AllColumnsToken");
        }
    }

    [TestCaseSource(nameof(Tokens))]
    [Parallelizable]
    public void GetCriteriaText_TokenFactoryArguments_RendersExpression(Expression<Func<Sample, bool>> predicate, string expected, object[] parameters) {
        OperationPreparator preparator = new();

        CriteriaVisitor.GetCriteriaText(predicate, EntityDescriptor.Create, new SQLiteInfo(), preparator);

        PreparedOperation operation = preparator.GetOperation(TestData.CreateDatabaseAccess(), false);
        Assert.That(operation.CommandText, Is.EqualTo(expected));
        Assert.That(operation.ConstantParameters, Is.EqualTo(parameters));
    }
}

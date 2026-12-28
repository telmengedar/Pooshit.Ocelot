using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Numerics;
using NUnit.Framework;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Tests.Entities;

namespace Pooshit.Ocelot.Tests.Data;

/// <summary>
/// predicates containing calls and conversions which change the result, each with its C# evaluation
/// </summary>
public static class CapturedValueCases {

    /// <summary>
    /// creates the table and inserts the sample rows
    /// </summary>
    /// <param name="entitymanager">access to an empty database</param>
    /// <returns>stored rows</returns>
    public static Sample[] Store(IEntityManager entitymanager) {
        entitymanager.Create<Sample>();
        PreparedOperation insert = entitymanager.Insert<Sample>()
                                                .Columns(r => r.Text, r => r.Dbl, r => r.Dec, r => r.Big, r => r.A, r => r.B, r => r.Kind, r => r.Maybe, r => r.MaybeBig, r => r.Tiny, r => r.Mask, r => r.Flt, r => r.Huge, r => r.Small)
                                                .Prepare();
        insert.Execute("xxa", 1.5, 1.5m, 3L, 7, 2, SampleKind.First, 1, 7L, (byte)3, SampleKind.Second, 1.5f, new BigInteger(7), (short)3);
        insert.Execute("XY", 1.0, 2.5m, 259L, 1, 1, SampleKind.Second, null, null, (byte)7, SampleKind.Second, 1.0f, new BigInteger(1), (short)-3);
        insert.Execute("abc", 2.0, 3.0m, 1L, 3, 3, SampleKind.First | SampleKind.Second, 3, 3L, (byte)200, SampleKind.First, 7.0f, new BigInteger(3), (short)200);
        insert.Execute("", -1.0, 0.0m, 0L, 0, 5, SampleKind.None, 0, 0L, (byte)0, SampleKind.None, 2.0f, new BigInteger(0), (short)0);
        return entitymanager.Load<Sample>().ExecuteEntities().ToArray();
    }

    static TestCaseData Case(string name, Expression<Func<Sample, bool>> predicate) {
        return new TestCaseData(predicate, predicate.Compile()).SetArgDisplayNames(name);
    }

    /// <summary>
    /// predicates returning the same rows on every database
    /// </summary>
    public static IEnumerable<TestCaseData> Shared {
        get {
            double fraction = 1.5;
            double? optional = 3.0;
            string padded = " abc ";
            string empty = "";
            int mask = 255;
            decimal exact = 7.5m;
            float single = 1.5f;
            long large = 3;
            BigInteger huge = 7;
            char code = '\u0007';
            SampleKind first = SampleKind.First;

            yield return Case("MaskedToByte", r => (byte)(r.A & 255) == 7);
            yield return Case("MaskedToShort", r => (short)(r.A & 0xFF) == 7);
            yield return Case("MaskedLongToInt", r => (int)(r.Big & 0xFFFF) == 259);
            yield return Case("MaskedByCapturedValue", r => (int)(r.Big & mask) == 3);
            yield return Case("ByteEnumWithoutColumnFlags", r => (r.Kind & ~r.Mask) == SampleKind.First);
            yield return Case("ByteEnumWithoutCapturedFlags", r => (r.Kind & ~first) == SampleKind.Second);
            yield return Case("RoundedSum", r => (int)(Math.Floor(r.Dbl) + 1) == 2);
            yield return Case("NegatedRounding", r => (int)-Math.Floor(r.Dbl) == -1);
            yield return Case("RoundedThroughDouble", r => (int)(double)Math.Floor(r.Dec) == 1);
            yield return Case("NarrowedCapturedDecimal", r => r.A == (int)exact);
            yield return Case("NarrowedCapturedSingle", r => r.A == (int)single);
            yield return Case("NarrowedCapturedBigInteger", r => r.A == (int)huge);
            yield return Case("NestedCapturedConversion", r => r.A == (int)(double)large);
            yield return Case("CapturedCharacter", r => r.A == code);
            yield return Case("FractionalFactor", r => r.A * 1.0 / r.B == 3.5);
            yield return Case("DecimalAsDouble", r => (double)r.Dec * 2 > 4.0);
            yield return Case("DoubleAsDecimal", r => (decimal)r.Dbl == 1.5m);
            yield return Case("SingleAsDouble", r => r.Flt == r.Dbl);

            yield return Case("NarrowedCapturedValue", r => r.Dbl == (int)fraction);
            yield return Case("NarrowedCapturedCalculation", r => r.Big == (int)(fraction * 2));
            yield return Case("NarrowedCapturedNullable", r => r.A == (int?)optional);
            yield return Case("CapturedStringCall", r => r.Text == padded.Trim());
            yield return Case("CapturedStringCallChain", r => r.A == padded.Trim().Length);
            yield return Case("CapturedStringCallBeforeTranslatedCall", r => r.Text.ToUpper() == padded.Trim().ToUpper());
            yield return Case("CapturedStringCallWithConstructedArgument", r => r.Text == padded.Trim(new[] { ' ' }));
            yield return Case("CapturedStringCallOnCondition", r => r.Text == (fraction > 1 ? padded : empty).Trim());
            yield return Case("CapturedStringPredicate", r => string.IsNullOrEmpty(empty) && r.A == 7);
            yield return Case("ShortMaskedByNegativeValue", r => (short)(r.Small & -2) == 2);
            yield return Case("ByteEnumFlag", r => (r.Kind & SampleKind.First) == SampleKind.First);
            yield return Case("RoundedColumn", r => (int)Math.Floor(r.Dbl) == 1);
            yield return Case("FractionalDivision", r => r.A / 2.0 == 3.5);
        }
    }
}

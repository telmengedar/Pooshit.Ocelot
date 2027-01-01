using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using Moq;
using NUnit.Framework;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Descriptors;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Entities.Operations.Expressions;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tokens;

namespace Pooshit.Ocelot.Tests.Operations;

[TestFixture, Parallelizable]
public class LiftedNegationTests {

    static Operands[] Store(IEntityManager entitymanager) {
        entitymanager.Create<Operands>();
        PreparedOperation insert = entitymanager.Insert<Operands>()
                                                .Columns(r => r.A, r => r.B, r => r.C, r => r.Flag, r => r.Other, r => r.Name, r => r.Maybe)
                                                .Prepare();
        foreach (int a in new[] { 0, 2 })
            foreach (bool flag in new[] { false, true })
                foreach (bool other in new[] { false, true })
                    foreach (bool? maybe in new bool?[] { null, false, true })
                        insert.Execute(a, 1, 1, flag, other, "apple", maybe);
        return entitymanager.Load<Operands>().ExecuteEntities().OrderBy(r => r.Id).ToArray();
    }

    static TestCaseData Predicate(string name, Expression<Func<Operands, bool>> predicate) {
        return Predicate(name, predicate, predicate.Compile());
    }

    static TestCaseData Predicate(string name, Expression<Func<Operands, bool>> predicate, Func<Operands, bool> evaluation) {
        return new TestCaseData(predicate, evaluation).SetArgDisplayNames(name);
    }

    static IEnumerable<TestCaseData> Predicates {
        get {
            bool? yes = true;
            bool? no = false;
            bool? none = null;
            bool?[] onlyFalse = [false];

            yield return Predicate("EqualsTrue", r => !r.Maybe == true);
            yield return Predicate("EqualsFalse", r => !r.Maybe == false);
            yield return Predicate("EqualsNull", r => !r.Maybe == null);
            yield return Predicate("DiffersFromNull", r => !r.Maybe != null);
            yield return Predicate("EqualsColumn", r => !r.Maybe == r.Flag);
            yield return Predicate("ColumnEquals", r => r.Flag == !r.Maybe);
            yield return Predicate("CastToBool", r => (bool)!r.Maybe, r => !r.Maybe == true);
            yield return Predicate("DoubleEqualsTrue", r => !!r.Maybe == true);
            yield return Predicate("DoubleEqualsFalse", r => !!r.Maybe == false);
            yield return Predicate("DoubleCastToBool", r => (bool)!!r.Maybe, r => r.Maybe == true);
            yield return Predicate("UnderAndAlso", r => !r.Maybe == true && r.A > 0);
            yield return Predicate("UnderOrElse", r => !r.Maybe == true || r.A == 2);
            yield return Predicate("CastUnderAndAlso", r => r.A > 0 && (bool)!r.Maybe, r => r.A > 0 && !r.Maybe == true);
            yield return Predicate("OfLiftedColumn", r => !(bool?)r.Flag == true);
            yield return Predicate("UnderBitwiseAnd", r => (!r.Maybe & r.Flag) == true);
            yield return Predicate("InCollection", r => onlyFalse.Contains(!r.Maybe));
            yield return Predicate("OfCapturedTrue", r => !yes == true || r.A == 2);
            yield return Predicate("OfCapturedFalse", r => !no == true && r.A == 2);
            yield return Predicate("OfCapturedNull", r => !none == true || r.A == 2);
            yield return Predicate("ColumnEqualsCaptured", r => r.Flag == !yes);
            yield return Predicate("InPredicateToken", r => DB.Predicate<Operands>(x => !x.Maybe == true).Bool, r => !r.Maybe == true);
            yield return Predicate("InPropertyToken", r => DB.Property<Operands>(x => !x.Maybe).Type<bool?>() == true, r => !r.Maybe == true);
        }
    }

    [TestCaseSource(nameof(Predicates))]
    [Parallelizable]
    public void ExecuteEntities_NegatedNullableBoolOnSqlite_ReturnsCSharpRows(Expression<Func<Operands, bool>> predicate, Func<Operands, bool> evaluation) {
        IEntityManager entitymanager = TestData.CreateEntityManager();
        Operands[] stored = Store(entitymanager);
        long[] expected = stored.Where(evaluation).Select(r => r.Id).ToArray();

        long[] result = entitymanager.Load<Operands>().Where(predicate).ExecuteEntities().Select(r => r.Id).ToArray();

        Assert.That(expected, Is.Not.Empty.And.Length.LessThan(stored.Length));
        Assert.That(result, Is.EquivalentTo(expected));
    }

    static TestCaseData Assignment(string name, Expression<Func<Operands, bool>> setter, Func<Operands, bool?> value) {
        return new TestCaseData(setter, value).SetArgDisplayNames(name);
    }

    static IEnumerable<TestCaseData> Assignments {
        get {
            bool? yes = true;

            yield return Assignment("Toggle", r => r.Maybe == !r.Maybe, r => !r.Maybe);
            yield return Assignment("Double", r => r.Maybe == !!r.Maybe, r => r.Maybe);
            yield return Assignment("OfColumn", r => r.Maybe == !(bool?)r.Flag, r => !(bool?)r.Flag);
            yield return Assignment("OfCaptured", r => r.Maybe == !yes, _ => false);
        }
    }

    static IEnumerable<TestCaseData> ChainedAssignments {
        get {
            bool? yes = true;

            yield return Assignment("ChainUnderAnd", r => r.Maybe == !r.Maybe & r.Flag, r => r.Maybe == null ? null : !r.Maybe & r.Flag);
            yield return Assignment("ChainUnderTwoAnds", r => r.Maybe == !r.Maybe & r.Flag & r.Other, r => r.Maybe == null ? null : !r.Maybe & r.Flag & r.Other);
            yield return Assignment("ChainUnderOr", r => r.Maybe == !r.Maybe | r.Flag, r => r.Maybe == null ? null : !r.Maybe | r.Flag);
            yield return Assignment("ChainUnderEquality", r => r.Maybe == !r.Maybe == r.Flag, r => r.Maybe == null ? null : !r.Maybe == r.Flag);
            yield return Assignment("ChainUnderAndAlso", r => r.Maybe == !r.Maybe && r.Flag, r => !r.Maybe & r.Flag);
            yield return Assignment("ChainUnderOrElse", r => r.Maybe == !r.Maybe || r.Flag, r => !r.Maybe | r.Flag);
            yield return Assignment("ChainOfLiftedColumn", r => r.Maybe == !(bool?)r.Other & r.Flag, r => !(bool?)r.Other & r.Flag);
            yield return Assignment("ChainDouble", r => r.Maybe == !!r.Maybe & r.Flag, r => r.Maybe == null ? null : r.Maybe & r.Flag);
            yield return Assignment("ChainOverAnd", r => r.Maybe == !(r.Maybe & r.Flag) & r.Other, r => r.Maybe == null ? null : !(r.Maybe & r.Flag) & r.Other);
            yield return Assignment("ChainOfCaptured", r => r.Maybe == !yes & r.Flag, _ => false);
            yield return Assignment("ChainInPropertyToken", r => r.Maybe == DB.Property<Operands>(x => !x.Maybe).Type<bool?>(), r => !r.Maybe);
            yield return Assignment("ChainInPropertyTokenUnderAnd", r => r.Maybe == DB.Property<Operands>(x => !x.Maybe).Type<bool?>() & r.Flag,
                r => r.Maybe == null ? null : !r.Maybe & r.Flag);
            yield return Assignment("ChainInPropertyTokenUnderOr", r => r.Maybe == DB.Property<Operands>(x => !x.Maybe).Type<bool?>() | r.Flag,
                r => r.Maybe == null ? null : !r.Maybe | r.Flag);
        }
    }

    [TestCaseSource(nameof(Assignments))]
    [TestCaseSource(nameof(ChainedAssignments))]
    [Parallelizable]
    public void Set_NegatedNullableBoolOnSqlite_AssignsCSharpValue(Expression<Func<Operands, bool>> setter, Func<Operands, bool?> value) {
        IEntityManager entitymanager = TestData.CreateEntityManager();
        bool?[] expected = Store(entitymanager).Select(value).ToArray();

        entitymanager.Update<Operands>().Set(setter).Execute();

        bool?[] result = entitymanager.Load<Operands>().ExecuteEntities().OrderBy(r => r.Id).Select(r => r.Maybe).ToArray();
        Assert.That(result, Is.EqualTo(expected));
    }

    static TestCaseData Rendering(string name, IDBInfo dbinfo, Expression<Func<Operands, bool>> predicate, string expected) {
        return new TestCaseData(dbinfo, predicate, expected).SetArgDisplayNames(name);
    }

    static IEnumerable<TestCaseData> Renderings {
        get {
            yield return Rendering("PostgresNegatedNullableBool", new PostgreInfo(), r => !r.Maybe == true, "( NOT \"maybe\" ) = @1");
            yield return Rendering("MySqlNegatedNullableBool", new MySQLInfo(), r => !r.Maybe == true, "( NOT `maybe` ) = @1");
            yield return Rendering("MsSqlNegatedNullableBool", new MsSqlInfo(), r => !r.Maybe == true, "~ \"maybe\" = @1");
            yield return Rendering("MsSqlNegatedNullableBoolRight", new MsSqlInfo(), r => r.Flag == !r.Maybe, "\"flag\" = ~ \"maybe\"");
            yield return Rendering("MsSqlDoubleNegatedNullableBool", new MsSqlInfo(), r => !!r.Maybe == true, "~ ( ~ \"maybe\" ) = @1");
            yield return Rendering("MsSqlNegatedNullableBoolUnderAnd", new MsSqlInfo(), r => (!r.Maybe & r.Flag) == true, "( ~ \"maybe\" & \"flag\" ) = @1");
            yield return Rendering("PostgresComplementedNullableInt", new PostgreInfo(), r => ~(int?)r.A == -1, "~ \"a\" = @1");
            yield return Rendering("PostgresComplementedInt", new PostgreInfo(), r => ~r.A == -1, "~ \"a\" = @1");
        }
    }

    [TestCaseSource(nameof(Renderings))]
    [Parallelizable]
    public void GetCriteriaText_UnaryNot_RendersOperatorOfOperandAndDialect(IDBInfo dbinfo, Expression<Func<Operands, bool>> predicate, string expected) {
        OperationPreparator preparator = new();

        CriteriaVisitor.GetCriteriaText(predicate, EntityDescriptor.Create, dbinfo, preparator);

        Assert.That(preparator.GetOperation(TestData.CreateDatabaseAccess(), false).CommandText, Is.EqualTo(expected));
    }

    static TestCaseData AssignmentRendering(string name, IDBInfo dbinfo, Expression<Func<Operands, bool>> setter, string expected) {
        return new TestCaseData(dbinfo, setter, expected).SetArgDisplayNames(name);
    }

    static IEnumerable<TestCaseData> AssignmentRenderings {
        get {
            yield return AssignmentRendering("MsSqlToggle", new MsSqlInfo(), r => r.Maybe == !r.Maybe, "\"maybe\" = ~ \"maybe\"");
            yield return AssignmentRendering("MsSqlChain", new MsSqlInfo(), r => r.Maybe == !r.Maybe & r.Flag, "\"maybe\" = ~ \"maybe\" & \"flag\"");
            yield return AssignmentRendering("MySqlChain", new MySQLInfo(), r => r.Maybe == !r.Maybe & r.Flag, "`maybe` = ( NOT `maybe` ) & `flag`");
            yield return AssignmentRendering("PostgresChain", new PostgreInfo(), r => r.Maybe == !r.Maybe && r.Flag, "\"maybe\" = ( NOT \"maybe\" ) AND \"flag\"");
            yield return AssignmentRendering("MySqlChainInPropertyToken", new MySQLInfo(),
                r => r.Maybe == DB.Property<Operands>(x => !x.Maybe).Type<bool?>() & r.Flag, "`maybe` = ( NOT `maybe` ) & `flag`");
        }
    }

    [TestCaseSource(nameof(AssignmentRenderings))]
    [Parallelizable]
    public void GetAssignmentText_NegatedNullableBool_RendersOperatorOfDialect(IDBInfo dbinfo, Expression<Func<Operands, bool>> setter, string expected) {
        OperationPreparator preparator = new();

        CriteriaVisitor.GetAssignmentText(setter, EntityDescriptor.Create, dbinfo, preparator);

        Assert.That(preparator.GetOperation(TestData.CreateDatabaseAccess(), false).CommandText, Is.EqualTo(expected));
    }

    [Test, Parallelizable]
    public void GetCriteriaText_NegatedNullableBoolForForeignDbInfo_RendersNot() {
        Mock<IDBInfo> dbinfo = new();
        dbinfo.Setup(i => i.MaskColumn("maybe")).Returns("maybe");
        OperationPreparator preparator = new();
        Expression<Func<Operands, bool>> predicate = r => (bool)!r.Maybe;

        CriteriaVisitor.GetCriteriaText(predicate, EntityDescriptor.Create, dbinfo.Object, preparator);

        Assert.That(preparator.GetOperation(TestData.CreateDatabaseAccess(), false).CommandText, Is.EqualTo("NOT maybe"));
    }
}

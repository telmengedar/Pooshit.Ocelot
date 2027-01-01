using System;
using Microsoft.Data.Sqlite;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Operations.Tables;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tokens;
using Pooshit.Ocelot.Tokens.Operations;

namespace Pooshit.Ocelot.Tests.Operations;

[TestFixture, Parallelizable]
public class OperationTokenGroupingTests {

    [TestCaseSource(typeof(TokenGroupingCases), nameof(TokenGroupingCases.Shared))]
    [Parallelizable]
    public void Where_ComposedTokensOnSqlite_AffectsCSharpRows((ISqlToken, CriteriaOperator)[] clauses, Func<Operands, bool> evaluation) {
        TokenGroupingCases.AssertRows(TestData.CreateDatabaseAccess(), clauses, evaluation);
    }

    [TestCase("sqlite")]
    [TestCase("postgres")]
    [TestCase("mysql")]
    [TestCase("mssql")]
    [Parallelizable]
    public void ToSql_MixedBitwiseAndShiftOperands_EnclosesEveryNestedOperation(string dialect) {
        IDBInfo info = dialect switch { "sqlite" => new SQLiteInfo(), "postgres" => new PostgreInfo(), "mysql" => new MySQLInfo(), _ => new MsSqlInfo() };
        ISqlToken token = new OperationToken(new OperationToken(DB.Column("a"), Operand.Or, DB.Column("b")),
                                             Operand.And,
                                             new OperationToken(DB.Column("c"), Operand.ShiftLeft, new OperationToken(DB.Column("d"), Operand.ExclusiveOr, DB.Column("e"))));
        LoadDataOperation load = new EntityManager(ClientFactory.Create(new SqliteConnection("Data Source=:memory:"), info)).LoadData("operands").Columns("id");

        string command = load.Where(token).Prepare().CommandText;

        Assert.That(command.Replace(" ", "").Replace("[", "").Replace("]", "").Replace(info.ColumnIndicator, ""), Does.EndWith($"WHERE(a|b)&(c<<(d{info.ExclusiveOrTerm}e))"));
    }

    [TestCase(CriteriaOperator.AND, "AND")]
    [TestCase(CriteriaOperator.OR, "OR")]
    [Parallelizable]
    public void Where_RepeatedMergeOperator_EnclosesOnlyTheClauses(CriteriaOperator mergeOp, string keyword) {
        ISqlToken clause = DB.Predicate<Operands>(r => r.B == 1);
        LoadDataOperation load = TestData.CreateEntityManager().LoadData("operands").Columns("id");

        string command = load.Where(clause).Where(clause, mergeOp).Where(clause, mergeOp).Prepare().CommandText;

        Assert.That(command.Replace(" ", ""), Does.EndWith($"WHERE([b]=@1){keyword}([b]=@2){keyword}([b]=@3)"));
    }

    [TestCase(Operand.Equal, "=")]
    [TestCase(Operand.Less, "<")]
    [Parallelizable]
    public void ToSql_ComparisonOfSameComparison_EnclosesTheNestedOne(Operand comparison, string symbol) {
        ISqlToken token = new OperationToken(new OperationToken(DB.Column("a"), comparison, DB.Column("b")), comparison, DB.Column("flag"));
        LoadDataOperation load = TestData.CreateEntityManager().LoadData("operands").Columns("id");

        string command = load.Where(token).Prepare().CommandText;

        Assert.That(command.Replace(" ", "").Replace("[", "").Replace("]", ""), Does.EndWith($"WHERE(a{symbol}b){symbol}flag"));
    }
}

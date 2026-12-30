using System;
using NUnit.Framework;
using Pooshit.Ocelot.Entities.Operations.Tables;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tokens;

namespace Pooshit.Ocelot.Tests.Postgres;

[TestFixture, Parallelizable]
public class PostgresOperationTokenGroupingTests {

    [TestCaseSource(typeof(TokenGroupingCases), nameof(TokenGroupingCases.Shared))]
    [Parallelizable]
    public void Where_ComposedTokensOnPostgres_AffectsCSharpRows((ISqlToken, CriteriaOperator)[] clauses, Func<Operands, bool> evaluation) {
        using PostgresTestDatabase database = new();
        TokenGroupingCases.AssertRows(database.CreateClient(), clauses, evaluation);
    }
}

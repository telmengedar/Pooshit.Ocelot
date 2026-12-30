using System;
using System.Collections.Generic;
using System.Linq.Expressions;
using NUnit.Framework;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tokens;
using Pooshit.Ocelot.Tokens.Operations;

namespace Pooshit.Ocelot.Tests.Data;

/// <summary>
/// update setters whose assignment is the root of the expression, each with the assigned column and its C# value
/// </summary>
public static class SetterGroupingCases {

    /// <summary>
    /// setters supported by every tested database
    /// </summary>
    public static IEnumerable<TestCaseData> Shared {
        get {
            yield return Case("RightSubtraction", r => r.A == r.A - (r.B - 1), r => r.A, r => r.A - (r.B - 1));
            yield return Case("ComparisonChain", r => r.Flag == (r.A < r.B == r.Other), r => r.Flag, r => r.A < r.B == r.Other);
            yield return Case("NotInsideComparison", r => r.Flag == (!r.Flag == r.Other), r => r.Flag, r => !r.Flag == r.Other);
            yield return Case("NullComparisonValue", r => r.Flag == (r.Name == null), r => r.Flag, r => r.Name == null);
        }
    }

    /// <summary>
    /// chained setters holding a token, supported by every tested database
    /// </summary>
    public static IEnumerable<TestCaseData> Chained {
        get {
            ISqlToken either = new OperationToken(DB.Predicate<Operands>(x => x.A == 2), Operand.OrElse, DB.Predicate<Operands>(x => x.B == 1));

            yield return Case("NotTokenInsideChain", r => r.Flag == r.Other == DB.Predicate<Operands>(x => !x.Flag).Bool == r.Other, r => r.Flag, r => r.Other == !r.Flag == r.Other);
            yield return Case("NotTokenAfterInequalityInChain", r => r.Flag == r.Other != DB.Predicate<Operands>(x => !x.Flag).Bool == r.Other, r => r.Flag, r => r.Other != !r.Flag == r.Other);
            yield return Case("NegatedComparisonTokenStartsChain", r => r.Flag == DB.Predicate<Operands>(x => !(x.A == 2)).Bool == r.Other, r => r.Flag, r => !(r.A == 2) == r.Other);
            yield return Case("NegatedComparisonTokenInsideChain", r => r.Flag == r.Other == DB.Predicate<Operands>(x => !(x.A == 2)).Bool == r.Other, r => r.Flag, r => r.Other == !(r.A == 2) == r.Other);
            yield return Case("OrTokenEndsChain", r => r.Flag == r.Other == DB.Predicate<Operands>(x => x.A == 2 || x.B == 1).Bool, r => r.Flag, r => r.Other == (r.A == 2 || r.B == 1));
            yield return Case("ComparisonTokenEndsChain", r => r.Flag == r.Other == DB.Predicate<Operands>(x => x.A == 2).Bool, r => r.Flag, r => r.Other == (r.A == 2));
            yield return Case("OperationTokenEndsChain", r => r.Flag == r.Other == either.Bool, r => r.Flag, r => r.Other == (r.A == 2 || r.B == 1));
        }
    }

    static TestCaseData Case(string name, Expression<Func<Operands, bool>> setter, Func<Operands, object> column, Func<Operands, object> value) {
        return new TestCaseData(setter, column, value).SetArgDisplayNames(name);
    }
}

using System;
using System.Linq.Expressions;

namespace Pooshit.Ocelot.Entities.Operations.Expressions;

/// <summary>
/// predicates which all have to match
/// </summary>
class ConjunctionExpression : Expression {

    ConjunctionExpression(Expression[] predicates) {
        Predicates = predicates;
    }

    /// <summary>
    /// predicates in the order they were specified
    /// </summary>
    public Expression[] Predicates { get; }

    /// <inheritdoc />
    public override ExpressionType NodeType => ExpressionType.Extension;

    /// <inheritdoc />
    public override Type Type => typeof(bool);

    /// <summary>
    /// combines a predicate with already specified ones
    /// </summary>
    /// <param name="existing">predicates specified so far, null if there are none</param>
    /// <param name="predicate">predicate to add, null to add nothing</param>
    /// <returns>expression matching all specified predicates</returns>
    public static Expression Combine(Expression existing, Expression predicate) {
        if(predicate == null)
            return existing;
        return existing switch {
            null => predicate,
            ConjunctionExpression conjunction => new ConjunctionExpression([..conjunction.Predicates, predicate]),
            _ => new ConjunctionExpression([existing, predicate])
        };
    }
}

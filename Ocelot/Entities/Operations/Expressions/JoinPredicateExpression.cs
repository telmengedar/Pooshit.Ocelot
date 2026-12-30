using System;
using System.Linq.Expressions;

namespace Pooshit.Ocelot.Entities.Operations.Expressions;

/// <summary>
/// predicate whose second parameter refers to a specific join
/// </summary>
class JoinPredicateExpression : Expression {

    JoinPredicateExpression(Expression predicate, JoinOperation join) {
        Predicate = predicate;
        Join = join;
    }

    /// <summary>
    /// predicate with a parameter for the loaded and the joined entity
    /// </summary>
    public Expression Predicate { get; }

    /// <summary>
    /// join the second parameter refers to
    /// </summary>
    public JoinOperation Join { get; }

    /// <inheritdoc />
    public override ExpressionType NodeType => ExpressionType.Extension;

    /// <inheritdoc />
    public override Type Type => typeof(bool);

    /// <summary>
    /// binds the second parameter of a predicate to a join
    /// </summary>
    /// <param name="predicate">predicate to bind, null to bind nothing</param>
    /// <param name="join">join the second parameter refers to</param>
    /// <returns>bound predicate, null if there is no predicate</returns>
    public static Expression Bind(Expression predicate, JoinOperation join) {
        return predicate == null ? null : new JoinPredicateExpression(predicate, join);
    }
}

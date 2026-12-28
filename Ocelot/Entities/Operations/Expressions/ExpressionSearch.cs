using System;
using System.Linq.Expressions;

namespace Pooshit.Ocelot.Entities.Operations.Expressions;

/// <summary>
/// searches an expression tree for a node
/// </summary>
class ExpressionSearch : ExpressionVisitor {
    readonly Func<Expression, bool> match;
    readonly Func<Expression, bool> skip;
    bool found;

    ExpressionSearch(Func<Expression, bool> match, Func<Expression, bool> skip) {
        this.match = match;
        this.skip = skip;
    }

    /// <summary>
    /// determines whether a tree contains a matching node outside of the skipped branches
    /// </summary>
    public static bool Contains(Expression expression, Func<Expression, bool> match, Func<Expression, bool> skip = null) {
        ExpressionSearch search = new(match, skip);
        search.Visit(expression);
        return search.found;
    }

    /// <inheritdoc />
    public override Expression Visit(Expression node) {
        if (node == null || found || skip != null && skip(node))
            return node;

        if (!match(node))
            return base.Visit(node);

        found = true;
        return node;
    }
}

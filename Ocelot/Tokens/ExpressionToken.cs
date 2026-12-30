using System;
using System.Linq.Expressions;
using Pooshit.Ocelot.Entities.Descriptors;
using Pooshit.Ocelot.Entities.Operations.Expressions;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Info;

namespace Pooshit.Ocelot.Tokens {
    
    /// <summary>
    /// expression translated to sql
    /// </summary>
    public class ExpressionToken : SqlToken {
        internal ExpressionToken(Expression expression, bool useBraces=false) {
            Expression = expression;
            UsesBraces = useBraces;
        }

        internal Expression Expression { get; }

        internal bool UsesBraces { get; }

        /// <inheritdoc />
        public override void ToSql(IDBInfo dbinfo, IOperationPreparator preparator, Func<Type, EntityDescriptor> models, string tablealias) {
            if (UsesBraces)
                preparator.AppendText("(");
            CriteriaVisitor.GetCriteriaText(Expression, models, dbinfo, preparator, tablealias);
            if (UsesBraces)
                preparator.AppendText(")");
        }
    }
}
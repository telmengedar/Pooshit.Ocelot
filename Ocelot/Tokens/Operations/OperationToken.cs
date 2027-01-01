using System;
using Pooshit.Ocelot.Entities.Descriptors;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Tokens.Values;

namespace Pooshit.Ocelot.Tokens.Operations {
    
    /// <summary>
    /// token used to represent an operation
    /// </summary>
    public class OperationToken : SqlToken {
        readonly ISqlToken lhs;
        readonly Operand op;
        readonly ISqlToken rhs;

        /// <summary>
        /// creates a new <see cref="OperationToken"/>
        /// </summary>
        /// <param name="lhs">left hand side operand</param>
        /// <param name="op">operator</param>
        /// <param name="rhs">right hand side operand</param>
        public OperationToken(ISqlToken lhs, Operand op, ISqlToken rhs) {
            this.lhs = lhs;
            this.op = op;
            this.rhs = rhs;
        }

        void AppendOperand(IDBInfo dbinfo, IOperationPreparator preparator) {
            switch (op) {
                case Operand.Not:
                    preparator.AppendText("!");
                    break;
                case Operand.Negate:
                    preparator.AppendText("~");
                    break;
                case Operand.Multiply:
                    preparator.AppendText("*");
                    break;
                case Operand.Divide:
                    preparator.AppendText("/");
                    break;
                case Operand.Add:
                    preparator.AppendText("+");
                    break;
                case Operand.Subtract:
                    preparator.AppendText("-");
                    break;
                case Operand.Like:
                    preparator.AppendText("LIKE");
                    break;
                case Operand.NotLike:
                    preparator.AppendText("NOT LIKE");
                    break;
                case Operand.NotEqual:
                    preparator.AppendText("<>");
                    break;
                case Operand.Equal:
                    preparator.AppendText("=");
                    break;
                case Operand.Less:
                    preparator.AppendText("<");
                    break;
                case Operand.LessOrEqual:
                    preparator.AppendText("<=");
                    break;
                case Operand.Greater:
                    preparator.AppendText(">");
                    break;
                case Operand.GreaterOrEqual:
                    preparator.AppendText(">=");
                    break;
                case Operand.And:
                    preparator.AppendText("&");
                    break;
                case Operand.Or:
                    preparator.AppendText("|");
                    break;
                case Operand.ExclusiveOr:
                    preparator.AppendText(dbinfo.ExclusiveOrTerm);
                    break;
                case Operand.AndAlso:
                    preparator.AppendText("AND");
                    break;
                case Operand.OrElse:
                    preparator.AppendText("OR");
                    break;
                case Operand.ShiftLeft:
                    preparator.AppendText("<<");
                    break;
                case Operand.ShiftRight:
                    preparator.AppendText(">>");
                    break;
                case Operand.L1Distance:
                    preparator.AppendText("<+>");
                break;
                case Operand.L2Distance:
                    preparator.AppendText("<->");
                break;
                case Operand.CosineDistance:
                    preparator.AppendText("<=>");
                break;
                case Operand.InnerProduct:
                    preparator.AppendText("<#>");
                break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        bool ContinuesChain(ISqlToken operand, bool isLeft) {
            if (operand is not OperationToken operation || operation.op != op)
                return false;

            if (op is Operand.AndAlso or Operand.OrElse)
                return true;

            return isLeft && op is Operand.Multiply or Operand.Divide or Operand.Add or Operand.Subtract or Operand.And or Operand.Or or Operand.ExclusiveOr or Operand.ShiftLeft or Operand.ShiftRight;
        }

        void AppendGrouped(ISqlToken operand, bool isLeft, IDBInfo dbinfo, IOperationPreparator preparator, Func<Type, EntityDescriptor> models, string tablealias) {
            bool enclose = operand is ExpressionToken or OperationToken or PropertyToken && !ContinuesChain(operand, isLeft);
            if (enclose)
                preparator.AppendText("(");
            operand.ToSql(dbinfo, preparator, models, tablealias);
            if (enclose)
                preparator.AppendText(")");
        }

        /// <inheritdoc />
        public override void ToSql(IDBInfo dbinfo, IOperationPreparator preparator, Func<Type, EntityDescriptor> models, string tablealias) {
            if (lhs != null)
                AppendGrouped(lhs, true, dbinfo, preparator, models, tablealias);

            AppendOperand(dbinfo, preparator);

            if (rhs != null)
                AppendGrouped(rhs, false, dbinfo, preparator, models, tablealias);
        }
    }
}
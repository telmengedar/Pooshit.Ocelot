using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using Pooshit.Ocelot.Entities.Descriptors;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Fields;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Tokens;
using Pooshit.Ocelot.Tokens.Expressions;
using Pooshit.Ocelot.Tokens.Operations;
using Pooshit.Ocelot.Tokens.Values;
using Converter = Pooshit.Ocelot.Extern.Converter;

namespace Pooshit.Ocelot.Entities.Operations.Expressions;

/// <summary>
/// visits an expression tree to convert it to sql
/// </summary>
public class CriteriaVisitor : ExpressionVisitor {
    static readonly (ExpressionType Operation, bool IsBoolean, bool IsRight) chainPosition = (ExpressionType.Assign, false, false);
    readonly Dictionary<string, string> aliases = new();
    readonly Func<Type, EntityDescriptor> descriptorgetter;
    readonly IOperationPreparator preparator;
    readonly IDBInfo dbInfo;

    ExpressionType remainder = ExpressionType.Default;

    readonly IXprTranslator xprtranslator;
    readonly Stack<(ExpressionType Operation, bool IsBoolean, bool IsRight)> operations = new();
    readonly bool isPredicateExpression;
    bool isChainedAssignment;

    /// <summary>
    /// creates a new <see cref="CriteriaVisitor"/>
    /// </summary>
    /// <param name="descriptorgetter">func used to get entity models of types</param>
    /// <param name="preparator">preparator to fill with sql</param>
    /// <param name="dbInfo">database specific implementation info</param>
    /// <param name="isPredicateExpression">determines whether to use IS instead of = for null assignments or comparisions</param>
    /// <param name="aliases">known table aliases</param>
    public CriteriaVisitor(Func<Type, EntityDescriptor> descriptorgetter, IOperationPreparator preparator, IDBInfo dbInfo, bool isPredicateExpression, params Tuple<string, string>[] aliases) {
        xprtranslator = new XprTranslator(Visit);
        this.descriptorgetter = descriptorgetter;
        this.dbInfo = dbInfo;
        this.isPredicateExpression = isPredicateExpression;
        this.preparator = preparator;
        foreach(Tuple<string, string> alias in aliases)
            this.aliases[alias.Item1] = alias.Item2;
    }

    static IEnumerable<Tuple<string, string>> GetParameterAliases(LambdaExpression expression, params string[] aliases) {
        aliases = aliases.Where(a => a != null).ToArray();
        if(expression == null || aliases.Length == 0)
            yield break;

        int index = 0;
        foreach(ParameterExpression parameter in expression.Parameters) {
            yield return new(parameter.Name, aliases[index++]);
            if(index >= aliases.Length)
                yield break;
        }
    }
        
    /// <summary>
    /// appends the criteria text of the predicate to the operation
    /// </summary>
    /// <param name="expression">expression containing predicate</param>
    /// <param name="descriptorgetter">method used to get entity models</param>
    /// <param name="dbinfo">db info</param>
    /// <param name="preparator">operation to modify</param>
    /// <param name="aliases">alias to use for properties</param>
    public static void GetCriteriaText(Expression expression, Func<Type, EntityDescriptor> descriptorgetter, IDBInfo dbinfo, IOperationPreparator preparator, params string[] aliases) {
        if(expression is ConjunctionExpression conjunction) {
            for(int i = 0; i < conjunction.Predicates.Length; ++i) {
                if(i > 0)
                    preparator.AppendText("AND");
                preparator.AppendText("(");
                GetCriteriaText(conjunction.Predicates[i], descriptorgetter, dbinfo, preparator, aliases);
                preparator.AppendText(")");
            }
            return;
        }

        if(expression is JoinPredicateExpression joinPredicate) {
            GetCriteriaText(joinPredicate.Predicate, descriptorgetter, dbinfo, preparator, aliases[0], joinPredicate.Join.Alias);
            return;
        }

        CriteriaVisitor visitor = new(descriptorgetter, preparator, dbinfo, true, GetParameterAliases(expression as LambdaExpression, aliases).ToArray());
        visitor.Visit(expression);
    }

    /// <summary>
    /// appends the criteria text of the predicate to the operation
    /// </summary>
    /// <param name="expression">expression containing predicate</param>
    /// <param name="descriptorgetter">method used to get entity models</param>
    /// <param name="dbinfo">db info</param>
    /// <param name="preparator">operation to modify</param>
    /// <param name="aliases">alias to use for properties</param>
    public static void GetAssignmentText(Expression expression, Func<Type, EntityDescriptor> descriptorgetter, IDBInfo dbinfo, IOperationPreparator preparator, params string[] aliases) {

        CriteriaVisitor visitor = new(descriptorgetter, preparator, dbinfo, false, GetParameterAliases(expression as LambdaExpression, aliases).ToArray());
        visitor.isChainedAssignment = !IsRootAssignment(expression);
        visitor.Visit(expression);
    }

    static bool IsRootAssignment(Expression expression) {
        Expression body = expression is LambdaExpression lambda ? lambda.Body : expression;
        if(body is not BinaryExpression { NodeType: ExpressionType.Equal } assignment)
            return false;

        Expression target = assignment.Left;
        while(target is UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } conversion)
            target = conversion.Operand;
        return target is not BinaryExpression;
    }

    string GetColumnName(ParameterExpression parameter, PropertyInfo info) {
        EntityDescriptor descriptor = descriptorgetter(parameter.Type);
        EntityColumnDescriptor column = descriptor.GetColumnByProperty(info.Name);

        if(aliases.TryGetValue(parameter.Name, out string alias)) {
            IdentifierGuard.Qualified(alias, "alias");
            return string.Format("{1}.{0}", dbInfo.MaskColumn(column.Name), alias);
        }
        return dbInfo.MaskColumn(column.Name);
    }

    string GetOperant(ExpressionType type, bool isBoolean) {
        switch(type) {
            case ExpressionType.Equal:
                return "=";
            case ExpressionType.NotEqual:
                return "<>";
            case ExpressionType.LessThan:
                return "<";
            case ExpressionType.LessThanOrEqual:
                return "<=";
            case ExpressionType.GreaterThan:
                return ">";
            case ExpressionType.GreaterThanOrEqual:
                return ">=";
            case ExpressionType.And:
                return "&";
            case ExpressionType.AndAlso:
                return "AND";
            case ExpressionType.Or:
                return "|";
            case ExpressionType.OrElse:
                return "OR";
            case ExpressionType.ExclusiveOr:
                return dbInfo.ExclusiveOrTerm;
            case ExpressionType.Add:
                return "+";
            case ExpressionType.Negate:
            case ExpressionType.Subtract:
                return "-";
            case ExpressionType.Multiply:
                return "*";
            case ExpressionType.Divide:
                return "/";
            case ExpressionType.Not:
                if (isBoolean)
                    return "NOT";
                return "~";
            default:
                throw new InvalidOperationException("Operant not supported");
        }
    }

    int GetPriority(ExpressionType op, bool isBoolean) {
        switch(op) {
            case ExpressionType.NotEqual:
            case ExpressionType.Equal:
            case ExpressionType.LessThan:
            case ExpressionType.LessThanOrEqual:
            case ExpressionType.GreaterThan:
            case ExpressionType.GreaterThanOrEqual:
                return 4;
            case ExpressionType.And:
                return 5;
            case ExpressionType.AndAlso:
                return 9;
            case ExpressionType.Or:
                return 6;
            case ExpressionType.OrElse:
                return 10;
            case ExpressionType.ExclusiveOr:
                return 7;
            case ExpressionType.Add:
            case ExpressionType.Subtract:
                return 2;
            case ExpressionType.Multiply:
                return 1;
            case ExpressionType.Divide:
                return 0;
            case ExpressionType.Negate:
                return -1;
            case ExpressionType.Not:
                return isBoolean ? 8 : 3;
            default:
                throw new InvalidOperationException("Operant not supported");
        }
    }

    bool NeedsParenthesis(int priority) {
        if(operations.Count == 0)
            return false;

        (ExpressionType operation, bool isBoolean, bool isRight) = operations.Peek();
        int comparison = GetPriority(ExpressionType.Equal, false);
        int logicalNot = GetPriority(ExpressionType.Not, true);
        if(operation == chainPosition.Operation)
            return priority >= comparison;
        if(operation == ExpressionType.Negate || operation == ExpressionType.Not && !isBoolean)
            return priority >= 0;
        if(operation == ExpressionType.Not)
            return priority > comparison;

        int outer = GetPriority(operation, false);
        if(priority > outer)
            return true;
        if(isChainedAssignment)
            return false;
        if(operation == ExpressionType.ExclusiveOr)
            return true;
        if(priority == comparison)
            return outer >= comparison && outer < logicalNot;
        if(!isRight || operation is ExpressionType.AndAlso or ExpressionType.OrElse)
            return false;
        if(outer > comparison)
            return priority >= GetPriority(ExpressionType.Add, false);
        return priority == outer || operation == ExpressionType.Multiply && priority == GetPriority(ExpressionType.Divide, false);
    }

    void AppendParenthesized(int priority, Action append) {
        bool parenthesis = NeedsParenthesis(priority);
        if(parenthesis)
            preparator.AppendText("(");
        append();
        if(parenthesis)
            preparator.AppendText(")");
    }

    void VisitOperand(Expression operand, ExpressionType operation, bool isBoolean = false, bool isRight = false) {
        operations.Push((operation, isBoolean, isRight));
        Visit(operand);
        operations.Pop();
    }

    void AppendPredicate(Action<Func<Expression, Expression>> append) {
        if(isChainedAssignment) {
            append(Visit);
            return;
        }

        int priority = GetPriority(ExpressionType.Equal, false);
        AppendParenthesized(priority, () => append(operand => {
            VisitOperand(operand, ExpressionType.Equal);
            return operand;
        }));
    }
        
    void AddOperant(ExpressionType type, bool isBoolean) {
        switch(type) {
            case ExpressionType.Equal:
            case ExpressionType.NotEqual:
                if(isPredicateExpression || !isChainedAssignment && operations.Count > 0)
                    remainder = type;
                else preparator.AppendText(GetOperant(type, isBoolean)); 
                break;
            default:
                preparator.AppendText(GetOperant(type, isBoolean));
                break;
        }
    }

    void AppendValueRemainder() {
        switch(remainder) {
            case ExpressionType.Equal:
                preparator.AppendText("=");
                break;
            case ExpressionType.NotEqual:
                preparator.AppendText("<>");
                break;
        }
        remainder = ExpressionType.Default;
    }

    void AppendConstantValue(object value) {
        if(value == null) {
            switch(remainder) {
                case ExpressionType.Equal:
                    preparator.AppendText("IS");
                    break;
                case ExpressionType.NotEqual:
                    preparator.AppendText("IS NOT");
                    break;
            }
            preparator.AppendText("NULL");
        }
        else if(value is Enum) {
            AppendValueRemainder();
            object enumvalue = Converter.Convert(value, Enum.GetUnderlyingType(value.GetType()));
            AppendConstantValue(enumvalue);
        }
        else if (value is IDatabaseOperation dboperation) {
            AppendValueRemainder();
            dboperation.Prepare(preparator);
        }
        else {
            AppendValueRemainder();
            if (value is Array array and not byte[]) {
                if (dbInfo.SupportsArrayParameters) {
                    preparator.AppendParameter(value);
                }
                else {
                    for (int i = 0; i < array.Length; ++i) {
                        if (i > 0)
                            preparator.AppendText(",");
                        object avalue = array.GetValue(i);
                        preparator.AppendParameter(Converter.Convert(avalue, dbInfo.GetDBRepresentation(avalue.GetType())));
                    }
                }
            }
            else if(value is IDBField field)
                AppendField(field);
            else {
                preparator.AppendParameter(Converter.Convert(value, dbInfo.GetDBRepresentation(value.GetType())));
            }
        }

        remainder = ExpressionType.Default;
    }

    void AppendField(IDBField field) {
        (Expression nested, string alias) = field switch {
            ExpressionToken { UsesBraces: false } token => (token.Expression, null),
            PropertyToken token => (token.PropertyExpression, token.Alias),
            EntityField entity => (entity.FieldExpression, null),
            ConstantValue { Value: Expression expression } => (expression, null),
            _ => (null, (string)null)
        };

        bool isOperand = operations.TryPeek(out (ExpressionType Operation, bool IsBoolean, bool IsRight) enclosing);
        if(isOperand && nested != null) {
            CriteriaVisitor visitor = new(descriptorgetter, preparator, dbInfo, true, GetParameterAliases(nested as LambdaExpression, [alias]).ToArray());
            bool continuesChain = isChainedAssignment && enclosing.Operation is ExpressionType.Equal or ExpressionType.NotEqual;
            visitor.operations.Push(continuesChain ? chainPosition : enclosing);
            visitor.Visit(nested);
            return;
        }

        bool parenthesis = isOperand && field is OperationToken;
        if(parenthesis)
            preparator.AppendText("(");
        dbInfo.Append(field, preparator, descriptorgetter);
        if(parenthesis)
            preparator.AppendText(")");
    }

    internal void VisitDividend(Expression dividend) {
        VisitOperand(dividend, ExpressionType.Divide);
    }

    /// <inheritdoc />
    protected override Expression VisitConstant(ConstantExpression node) {
        AppendConstantValue(node.Value);
        return base.VisitConstant(node);
    }

    /// <summary>
    /// get host value of an expression (eg. value of a constant value expression, host of a property)
    /// </summary>
    /// <param name="expression">expression of which to get host</param>
    /// <returns>host of expression</returns>
    /// <exception cref="NotImplementedException">unsupported expression types</exception>
    public object GetHost(Expression expression) {
        if(expression == null)
            return null;

        if(expression is ConstantExpression constantExpression)
            return constantExpression.Value;
        if(expression is MemberExpression memberexpression) {
            object host = GetHost(memberexpression.Expression);
            if(memberexpression.Member is PropertyInfo info)
                return info.GetValue(host, null);
            if(memberexpression.Member is FieldInfo fieldInfo)
                return fieldInfo.GetValue(host);
            throw new NotImplementedException();
        }
        if(expression is LambdaExpression)
            return expression;
        if(expression is UnaryExpression unaryExpression)
            return unaryExpression.Operand;
        if(expression is MethodCallExpression methodcall) {
            return Invoke(methodcall);
        }
        if(expression is NewArrayExpression newarray)
            return CreateArray(newarray, GetHost);

        throw new NotImplementedException($"'{expression.Type}' not supported to get host of: {expression}");
    }

    static Array CreateArray(NewArrayExpression values, Func<Expression, object> resolve) {
        Array array = Array.CreateInstance(values.Type.GetElementType(), values.Expressions.Count);
        for(int i = 0; i < array.Length; ++i)
            array.SetValue(resolve(values.Expressions[i]), i);
        return array;
    }

    object Invoke(MethodCallExpression call) {
        Func<Expression, object> resolve = ArgumentResolver(call.Method, call.Type, call);
        return call.Method.Invoke(resolve(call.Object), call.Arguments.Select(resolve).ToArray());
    }

    Func<Expression, object> ArgumentResolver(MemberInfo member, Type result, Expression call) {
        bool buildsToken = member.DeclaringType?.Assembly == typeof(IDBField).Assembly && typeof(IDBField).IsAssignableFrom(result);
        return buildsToken ? GetHost : argument => GetValueArgument(argument, call);
    }

    object GetValueArgument(Expression argument, Expression call) {
        if(argument == null)
            return null;

        if(ExpressionAnalysis.IsCaptured(argument))
            return ExpressionAnalysis.Evaluate(argument);

        return argument switch {
            MethodCallExpression or MemberExpression { Expression: null } or UnaryExpression { NodeType: ExpressionType.Quote } => GetHost(argument),
            NewArrayExpression { NodeType: ExpressionType.NewArrayInit } values => CreateArray(values, value => GetValueArgument(value, call)),
            _ => throw new NotImplementedException($"'{argument}' uses a column or a database expression and can not be passed to a method computed in C#, compare the column directly, use a DB function or compute the value before the query: {call}")
        };
    }

    object GetValue(Expression node) {

        if(node is MemberExpression membernode) {
            if(membernode.NodeType == ExpressionType.MemberAccess) {
                object host = GetHost(membernode.Expression);
                if(membernode.Member is PropertyInfo info) {
                    if(host == null && !info.GetGetMethod().IsStatic)
                        throw new NullReferenceException("Null reference encountered");
                    return info.GetValue(host, null);
                }

                return ((FieldInfo)membernode.Member).GetValue(host);
            }

            if(membernode.NodeType == ExpressionType.Constant) {
                object item = ((ConstantExpression)membernode.Expression).Value;
                return ((PropertyInfo)membernode.Member).GetValue(item, null);
            }
        }
        else if(node is ConstantExpression expression) {
            return expression.Value;
        }

        throw new InvalidOperationException("nodetype not supported");
    }

    void AppendMemberValue(Expression expression, MemberInfo member) {
        if(expression.NodeType == ExpressionType.Convert)
            expression = (Expression)GetHost(expression);

        if(expression.NodeType == ExpressionType.Constant) {
            object item = ((ConstantExpression)expression).Value;
            object value = ((PropertyInfo)member).GetValue(item, null);
            AppendConstantValue(value);
        }
        else if(expression.NodeType == ExpressionType.Parameter) {
            preparator.AppendText(GetColumnName((ParameterExpression)expression, (PropertyInfo)member));
        }
        else if(expression.NodeType == ExpressionType.MemberAccess) {
            Type declaringType = ((PropertyInfo)member).DeclaringType;
            // references a parameter to be specified later when executing the operation
            if (declaringType != null && (declaringType == typeof(DBParameter)
                                          || declaringType.IsGenericType && declaringType.GetGenericTypeDefinition() == typeof(DBParameter<>))) {
                if (declaringType.GetGenericArguments().FirstOrDefault()?.IsArray ?? false)
                    preparator.AppendArrayParameter();
                else preparator.AppendParameter();
            }
            else if (declaringType != null && declaringType == typeof(string)) {
                switch (member.Name) {
                    case "Length":
                        dbInfo.Length(this, preparator, expression);
                        break;
                    default:
                        throw new InvalidOperationException($"Unknown member '{member.Name}' in string");
                }
            }
            else {
                object host = GetHost(expression);
                if(host == null && !((PropertyInfo)member).GetGetMethod().IsStatic)
                    throw new NullReferenceException("Null reference encountered");

                if(host is IDBField)
                    // always append dbfields directly
                    // since properties are only stubs for lambdas to work
                    AppendConstantValue(host);
                else {
                    object item = ((PropertyInfo)member).GetValue(host, null);
                    AppendConstantValue(item);
                }
            }
        }
        else
            throw new NotImplementedException();
    }

    /// <inheritdoc />
    protected override Expression VisitMember(MemberExpression node) {
        AppendValueRemainder();
        if (node.Member.DeclaringType == typeof(Xpr))
            return xprtranslator.TranslateProperty(node, preparator);
            
        if(node.Member is PropertyInfo) {
            Expression host = node.Expression ?? node;
            if(host is MethodCallExpression call) {
                VisitCallMember(node, call);
                return node;
            }
            AppendMemberValue(node.Expression ?? node, node.Member);
        }
        else if(node.Member is FieldInfo info) {
            if(node.Expression is ConstantExpression expression) {
                object item = expression.Value;
                object value = info.GetValue(item);
                AppendConstantValue(value);
            }
            else {
                object host = GetHost(node.Expression);
                AppendConstantValue(info.GetValue(host));
            }
            //else throw new NotSupportedException($"{$"Unsupported expression type '{node.Expression.NodeType}' with member '"}{node.Member.GetType()}'");
        }
        else
            throw new("Unsupported member type");
        return node;
    }

    void VisitCallMember(MemberExpression node, MethodCallExpression call) {
        if(ExpressionAnalysis.IsStubMember(node))
            VisitMethodCall(call);
        else if(ExpressionAnalysis.IsCaptured(node))
            AppendConstantValue(ExpressionAnalysis.Evaluate(node));
        else throw new NotImplementedException($"'{node.Member.Name}' on the result of '{call.Method.DeclaringType?.Name}.{call.Method.Name}' is not supported: {node}");
    }

    /// <inheritdoc />
    protected override Expression VisitUnary(UnaryExpression node) {
        if(node.NodeType is ExpressionType.Convert or ExpressionType.ConvertChecked)
            return VisitConversion(node);
        if(node.NodeType == ExpressionType.Quote)
            return base.VisitUnary(node);

        AppendValueRemainder();
        remainder = ExpressionType.Default;
        bool isBoolean = node.Operand.Type == typeof(bool) || node.Operand.Type == typeof(bool?) && dbInfo is not DBInfo { ComplementNegatesBoolean: true };
        bool negatesInChain = isBoolean && node.NodeType == ExpressionType.Not && operations.TryPeek(out (ExpressionType Operation, bool IsBoolean, bool IsRight) enclosing) && enclosing == chainPosition;
        if(isChainedAssignment || negatesInChain) {
            bool groupsNegation = isBoolean && node.Operand.Type == typeof(bool?);
            if(groupsNegation)
                preparator.AppendText("(");
            AddOperant(node.NodeType, isBoolean);
            Visit(node.Operand);
            if(groupsNegation)
                preparator.AppendText(")");
            return node;
        }

        AppendParenthesized(GetPriority(node.NodeType, isBoolean), () => {
            AddOperant(node.NodeType, isBoolean);
            VisitOperand(node.Operand, node.NodeType, isBoolean, true);
        });
        return node;
    }

    Expression VisitConversion(UnaryExpression node) {
        if(ExpressionAnalysis.IsEvaluated(node)) {
            AppendValueRemainder();
            AppendConstantValue(ExpressionAnalysis.Evaluate(node));
            return node;
        }

        if(ExpressionAnalysis.KeepsValue(node))
            return base.VisitUnary(node);

        bool truncates = ExpressionAnalysis.IsIntegral(node.Type) && !ExpressionAnalysis.IsIntegral(node.Operand.Type);
        string remedy = truncates ? "use Math.Floor, Math.Ceiling or Math.Round" : "drop the cast";
        throw new NotSupportedException($"Conversion from '{(Nullable.GetUnderlyingType(node.Operand.Type) ?? node.Operand.Type).Name}' to '{(Nullable.GetUnderlyingType(node.Type) ?? node.Type).Name}' can change the value and is not supported, {remedy}: {node}");
    }

    void EnsureDivisionKind(BinaryExpression division) {
        if(!ExpressionAnalysis.IsNumeric(division.Type))
            return;

        DBInfo info = dbInfo as DBInfo;
        if(ExpressionAnalysis.IsIntegral(division.Type)) {
            if(ExpressionAnalysis.HoldsUnprovenTruncation(division.Left, info) || ExpressionAnalysis.HoldsUnprovenTruncation(division.Right, info))
                throw new NotSupportedException($"Whole number division would be computed as fractional division, convert a captured value before building the expression, or drop the cast on a column and use floating division: {division}");
        }
        else if(ExpressionAnalysis.IsProvenWhole(division.Left, info) && ExpressionAnalysis.IsProvenWhole(division.Right, info))
            throw new NotSupportedException($"Fractional division would be computed as integer division, multiply an operand by 1.0: {division}");
    }

    /// <inheritdoc />
    protected override Expression VisitBinary(BinaryExpression node) {
        AppendValueRemainder();
        remainder = ExpressionType.Default;

        if(node.NodeType == ExpressionType.ArrayIndex) {
            if(GetValue(node.Left) is not Array array)
                throw new NullReferenceException("ArrayIndex without array");
            AppendConstantValue(array.GetValue((int)GetValue(node.Right)));
            return node;
        }

        if(node.NodeType == ExpressionType.Divide)
            EnsureDivisionKind(node);

        Expression left = node.Left;
        Expression right = node.Right;
        if(node.NodeType == ExpressionType.And) {
            left = ExpressionAnalysis.DropMaskedNarrowing(node.Left, node.Right);
            right = ExpressionAnalysis.DropMaskedNarrowing(node.Right, node.Left);
        }

        AppendParenthesized(GetPriority(node.NodeType, false), () => {
            VisitOperand(left, node.NodeType);
            AddOperant(node.NodeType, false);
            VisitOperand(right, node.NodeType, false, true);
        });
        return node;
    }

    /// <inheritdoc />
    protected override Expression VisitNew(NewExpression node) {
        object value = node.Constructor.Invoke(node.Arguments.Select(ArgumentResolver(node.Constructor, node.Type, node)).ToArray());
        AppendConstantValue(value);
        return node;
    }

    /// <inheritdoc />
    protected override Expression VisitNewArray(NewArrayExpression node) {
        /*if (dbinfo.SupportsArrayParameters) {
            object arrayValue = GetHost(node);
            preparator.AppendParameter(arrayValue);
        }
        else {*/
        bool first = true;
        foreach (Expression item in node.Expressions) {
            if (first) first = false;
            else preparator.AppendText(",");
            Visit(item);
        }
        //}

        return node;
    }

    /// <inheritdoc />
    protected override Expression VisitBlock(BlockExpression node) {
        //preparator.AppendText("(");
        Expression result = base.VisitBlock(node);
        //preparator.AppendText(")");
        return result;
    }

    /// <inheritdoc />
    protected override Expression VisitMethodCall(MethodCallExpression node) {
        AppendValueRemainder();

        bool isOperand = operations.TryPeek(out (ExpressionType Operation, bool IsBoolean, bool IsRight) enclosing) && !IsReplacedByField(node);
        if(isOperand)
            operations.Push((enclosing.Operation, enclosing.IsBoolean, false));

        Expression result = TranslateMethodCall(node);
        if(isOperand)
            operations.Pop();
        return result;
    }

    static bool IsReplacedByField(MethodCallExpression node) {
        return typeof(IDBField).IsAssignableFrom(node.Type) || typeof(IDBField).IsAssignableFrom(node.Method.DeclaringType);
    }

    Expression TranslateMethodCall(MethodCallExpression node) {
        if (node.Method.DeclaringType == typeof(Xpr))
            return xprtranslator.TranslateMethodCall(node, preparator);
            
        if(node.Method.DeclaringType == typeof(DBOperators)) {
            switch(node.Method.Name) {
                case "Like":
                    AppendPredicate(operand => {
                        operand(node.Arguments[0]);
                        preparator.AppendText(dbInfo.LikeTerm);
                        operand(node.Arguments[1]);
                    });
                    break;
                case "Replace":
                    dbInfo.Replace(this, preparator, node.Arguments[0], node.Arguments[1], node.Arguments[2]);
                    break;
                default:
                    throw new NotImplementedException();
            }
            return node;
        }

        if(node.Method.DeclaringType == typeof(Enumerable) || node.Method.DeclaringType == typeof(MemoryExtensions)) {
            switch(node.Method.Name) {
                case "Contains" when node.Arguments.Count == 2:
                    Expression collection = node.Arguments[0];
                    if(collection is MethodCallExpression spanConversion
                        && spanConversion.Method.Name == "op_Implicit"
                        && spanConversion.Arguments.Count == 1
                        && spanConversion.Method.DeclaringType is { IsConstructedGenericType: true } spanType
                        && spanType.GetGenericTypeDefinition() == typeof(ReadOnlySpan<>))
                        collection = spanConversion.Arguments[0];

                    AppendPredicate(operand => dbInfo.CreateInFragment(node.Arguments[1], collection, preparator, operand));
                    break;
                default:
                    throw new NotImplementedException($"'{node.Method}' is not supported");
            }

            return node;
        }

        if(node.Method.DeclaringType == typeof(string)) {
            switch(node.Method.Name) {
                case "ToUpper":
                    dbInfo.ToUpper(this, preparator, node.Object);
                    break;
                case "ToLower":
                    dbInfo.ToLower(this, preparator, node.Object);
                    break;
                default:
                    if(!ExpressionAnalysis.IsCaptured(node))
                        throw new NotImplementedException($"'{nameof(String)}.{node.Method.Name}' is not supported: {node}");
                    AppendConstantValue(ExpressionAnalysis.Evaluate(node));
                    break;
            }
            return node;
        }

        if(node.Method.DeclaringType == typeof(DBParameter)) {
            switch(node.Method.Name) {
                case "Index":
                    int index = (int)GetHost(node.Arguments.First());
                    preparator.AppendParameterIndex(index);
                    break;
                default:
                    throw new NotImplementedException();
            }

            return node;
        }

        if((node.Method.DeclaringType?.IsGenericType ?? false) && node.Method.DeclaringType.GetGenericTypeDefinition() == typeof(DBParameter<>)) {
            switch(node.Method.Name) {
                case "Index":
                    int index = (int)GetHost(node.Arguments.First());
                    preparator.AppendParameterIndex(index);
                    break;
                default:
                    throw new NotImplementedException();
            }

            return node;
        }

        if (node.Method.DeclaringType == typeof(DBFunction)) {

            switch (node.Method.Name) {
                case"Min":
                    preparator.AppendText("min(");
                break;
                case"Max":
                    preparator.AppendText("max(");
                break;
                case"Average":
                    preparator.AppendText("avg(");
                break;
                case"Sum":
                    preparator.AppendText("sum(");
                break;
                case"Total":
                    preparator.AppendText("total(");
                break;
                case"Count":
                    preparator.AppendText("count(");
                    if (node.Arguments.Count == 0)
                        preparator.AppendText("*");
                break;
            }

            ProcessExpressionList(node.Arguments, parameter => {
                if (parameter is NewArrayExpression arrayparameter) {
                    ProcessExpressionList(arrayparameter.Expressions, arrayargument => { Visit(arrayargument); });
                }
                else {
                    Visit(node.Arguments[0]);
                }
            });

            preparator.AppendText(")");
            return node;
        }

        if (node.Method.DeclaringType == typeof(DB)) {
            Expression result=dbInfo.Visit(this, node, preparator);
            if (result != null)
                return result;
        }

        if (node.Method.DeclaringType == typeof(Math)) {
            Expression result=dbInfo.Visit(this, node, preparator);
            if (result != null)
                return result;
        }

        if (node.Method.DeclaringType == typeof(Function)) {
            switch (node.Method.Name) {
                case nameof(Function.In):
                    if (node.Arguments.Count != 2)
                        throw new ArgumentException("Invalid method call, expected 2 arguments. First being value to check, second being collection");
                    AppendPredicate(operand => dbInfo.CreateInFragment(node.Arguments[0], node.Arguments[1], preparator, operand));
                    break;
                case nameof(Function.Contains):
                    if (node.Arguments.Count != 2)
                        throw new ArgumentException("Invalid method call, expected 2 arguments. First being range to check, second being value");
                    AppendPredicate(operand => dbInfo.CreateRangeContainsFragment(node.Arguments[0], node.Arguments[1], preparator, operand));
                    break;
                case nameof(Function.Match):
                    AppendPredicate(operand => dbInfo.CreateMatchFragment(node.Arguments[0], node.Arguments[1], preparator, operand));
                break;
                default:
                    throw new ArgumentException("Unsupported db function call");
            }

            return node;
        }

        if (node.Method.DeclaringType == typeof(IDBField) || node.Method.DeclaringType == typeof(DBField) || node.Method.DeclaringType == typeof(SqlToken)) {
            AppendConstantValue(GetHost(node.Object));
            return node;
        }
        AppendConstantValue(Invoke(node));
        return node;
    }

    void ProcessExpressionList(IEnumerable<Expression> expressions, Action<Expression> actions) {
        bool first = true;
        foreach (Expression expression in expressions) {
            if (first) first = false;
            else preparator.AppendText(",");

            actions(expression);
        }
    }
}
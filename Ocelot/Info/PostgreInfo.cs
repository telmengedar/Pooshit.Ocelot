using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.CustomTypes;
using Pooshit.Ocelot.Entities.Attributes;
using Pooshit.Ocelot.Entities.Descriptors;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Entities.Operations.Expressions;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Entities.Schema;
using Pooshit.Ocelot.Errors;
using Pooshit.Ocelot.Fields;
using Pooshit.Ocelot.Info.Postgre;
using Pooshit.Ocelot.Models;
using Pooshit.Ocelot.Schemas;
using Pooshit.Ocelot.Statements;
using Pooshit.Ocelot.Tokens;
using Pooshit.Ocelot.Tokens.Values;
using Converter = Pooshit.Ocelot.Extern.Converter;
using SchemaType = Pooshit.Ocelot.Schemas.SchemaType;

namespace Pooshit.Ocelot.Info;

/// <summary>
/// database specific logic for postgre databases
/// </summary>
public class PostgreInfo : DBInfo {
    const string UserDefinedType = "USER-DEFINED";

    const string FormattedTypesQuery = "SELECT a.attname, format_type(a.atttypid, a.atttypmod) FROM pg_attribute a WHERE a.attrelid = " + RelationByName + " AND a.attnum > 0 AND NOT a.attisdropped";

    const string RelationByName = "COALESCE(to_regclass(quote_ident(@1)), to_regclass(@1))";

    const string ResolveTableQuery = "SELECT n.nspname, c.relname FROM pg_class c JOIN pg_namespace n ON n.oid = c.relnamespace WHERE c.oid = " + RelationByName;

    const string UniqueConstraintsQuery = "SELECT conname FROM pg_constraint WHERE contype = 'u' AND conrelid = " + RelationByName;

    const string FingerprintPrefix = "ocelot:";

    const int MaxIdentifierLength = 63;

    static readonly Regex vectorType = new(@"^vector(\((?<dimensions>[0-9]{1,5})\))?$", RegexOptions.Compiled);

    readonly Type bigIntRangeType = Type.GetType("NpgsqlTypes.NpgsqlRange`1,Npgsql");
    readonly Type decimalRangeType = Type.GetType("NpgsqlTypes.NpgsqlRange`1,Npgsql");
    readonly Type intRangeType = Type.GetType("NpgsqlTypes.NpgsqlRange`1[System.Int32],Npgsql");
    readonly Type longRangeType = Type.GetType("NpgsqlTypes.NpgsqlRange`1[System.Int64],Npgsql");
    readonly Type dateRangeType = Type.GetType("NpgsqlTypes.NpgsqlRange`1[System.DateTime],Npgsql");

    readonly PropertyInfo lowerBigInt;
    readonly PropertyInfo upperBigInt;
    readonly PropertyInfo lowerInclusiveBigInt;
    readonly PropertyInfo upperInclusiveBigInt;

    readonly PropertyInfo lowerDecimal;
    readonly PropertyInfo upperDecimal;
    readonly PropertyInfo lowerInclusiveDecimal;
    readonly PropertyInfo upperInclusiveDecimal;
    readonly PropertyInfo lowerInfiniteDecimal;
    readonly PropertyInfo upperInfiniteDecimal;
    readonly PropertyInfo emptyDecimal;

    readonly PropertyInfo lowerInt;
    readonly PropertyInfo upperInt;
    readonly PropertyInfo lowerInclusiveInt;
    readonly PropertyInfo upperInclusiveInt;
        
    readonly PropertyInfo lowerLong;
    readonly PropertyInfo upperLong;
    readonly PropertyInfo lowerInclusiveLong;
    readonly PropertyInfo upperInclusiveLong;

    readonly PropertyInfo lowerDate;
    readonly PropertyInfo upperDate;
    readonly PropertyInfo lowerInclusiveDate;
    readonly PropertyInfo upperInclusiveDate;
        
    /// <summary>
    /// creates a new <see cref="PostgreInfo"/>
    /// </summary>
    public PostgreInfo() {
        bigIntRangeType = bigIntRangeType.MakeGenericType(typeof(BigInteger));
        lowerBigInt = bigIntRangeType.GetProperty("LowerBound");
        upperBigInt = bigIntRangeType.GetProperty("UpperBound");
        lowerInclusiveBigInt = bigIntRangeType.GetProperty("LowerBoundIsInclusive");
        upperInclusiveBigInt = bigIntRangeType.GetProperty("UpperBoundIsInclusive");

        decimalRangeType = decimalRangeType.MakeGenericType(typeof(BigInteger));
        lowerDecimal = decimalRangeType.GetProperty("LowerBound");
        upperDecimal = decimalRangeType.GetProperty("UpperBound");
        lowerInclusiveDecimal = decimalRangeType.GetProperty("LowerBoundIsInclusive");
        upperInclusiveDecimal = decimalRangeType.GetProperty("UpperBoundIsInclusive");
        lowerInfiniteDecimal = decimalRangeType.GetProperty("LowerBoundInfinite");
        upperInfiniteDecimal = decimalRangeType.GetProperty("UpperBoundInfinite");
        emptyDecimal = decimalRangeType.GetProperty("IsEmpty");

        lowerInt = intRangeType.GetProperty("LowerBound");
        upperInt = intRangeType.GetProperty("UpperBound");
        lowerInclusiveInt = intRangeType.GetProperty("LowerBoundIsInclusive");
        upperInclusiveInt = intRangeType.GetProperty("UpperBoundIsInclusive");

        lowerLong = longRangeType.GetProperty("LowerBound");
        upperLong = longRangeType.GetProperty("UpperBound");
        lowerInclusiveLong = longRangeType.GetProperty("LowerBoundIsInclusive");
        upperInclusiveLong = longRangeType.GetProperty("UpperBoundIsInclusive");

        lowerDate = dateRangeType.GetProperty("LowerBound");
        upperDate = dateRangeType.GetProperty("UpperBound");
        lowerInclusiveDate = dateRangeType.GetProperty("LowerBoundIsInclusive");
        upperInclusiveDate = dateRangeType.GetProperty("UpperBoundIsInclusive");
            
        AddFieldLogic<DBFunction>(AppendFunction);
        AddFieldLogic<LimitField>(AppendLimit);
        AddFieldLogic<CastToken>(AppendCast);
        AddFieldLogic<Aggregate>(AppendAggregate);
    }

    void AppendAggregate(Aggregate aggregate, IOperationPreparator preparator, Func<Type, EntityDescriptor> descriptorgetter, string tablealias) {
        string method = aggregate.Method;
        if (method == "ANY")
            method = "ANY_VALUE";
        
        preparator.AppendText(method).AppendText("(");
        if(aggregate.Arguments.Length > 0) {
            Append(aggregate.Arguments[0], preparator, descriptorgetter);
            foreach(IDBField field in aggregate.Arguments.Skip(1)) {
                preparator.AppendText(", ");
                Append(field, preparator, descriptorgetter);
            }
        }

        preparator.AppendText(")");
    }

    /// <inheritdoc />
    public override bool SupportsArrayParameters => true;

    /// <inheritdoc />
    public override Expression Visit(CriteriaVisitor visitor, Expression node, IOperationPreparator operation) {
        if (node is MethodCallExpression methodCall) {
            if (methodCall.Method.DeclaringType == typeof(DB)) {
                switch (methodCall.Method.Name) {
                    case "Cast":
                        switch ((CastType)visitor.GetHost(methodCall.Arguments[1])) {
                            case CastType.Date:
                                operation.AppendText("CAST(");
                                visitor.Visit(methodCall.Arguments[0]);
                                operation.AppendText("AS date)");
                                break;
                            case CastType.DateTime:
                                operation.AppendText("CAST(");
                                visitor.Visit(methodCall.Arguments[0]);
                                operation.AppendText("AS timestamp)");
                                break;
                            case CastType.Year:
                                operation.AppendText("EXTRACT(YEAR FROM");
                                visitor.Visit(methodCall.Arguments[0]);
                                operation.AppendText(")");
                                break;
                            case CastType.Month:
                                operation.AppendText("EXTRACT(MONTH FROM");
                                visitor.Visit(methodCall.Arguments[0]);
                                operation.AppendText(")");
                                break;
                            case CastType.DayOfMonth:
                                operation.AppendText("EXTRACT(DAY FROM");
                                visitor.Visit(methodCall.Arguments[0]);
                                operation.AppendText(")");
                                break;
                            case CastType.Hour:
                                operation.AppendText("EXTRACT(HOUR FROM");
                                visitor.Visit(methodCall.Arguments[0]);
                                operation.AppendText(")");
                                break;
                            case CastType.Minute:
                                operation.AppendText("EXTRACT(MINUTE FROM");
                                visitor.Visit(methodCall.Arguments[0]);
                                operation.AppendText(")");
                                break;
                            case CastType.Second:
                                operation.AppendText("EXTRACT(SECOND FROM");
                                visitor.Visit(methodCall.Arguments[0]);
                                operation.AppendText(")");
                                break;
                            case CastType.DayOfYear:
                                operation.AppendText("EXTRACT(DOY FROM");
                                visitor.Visit(methodCall.Arguments[0]);
                                operation.AppendText(")");
                                break;
                            case CastType.DayOfWeek:
                                operation.AppendText("EXTRACT(DOW FROM");
                                visitor.Visit(methodCall.Arguments[0]);
                                operation.AppendText(")");
                                break;
                            case CastType.WeekOfYear:
                                operation.AppendText("EXTRACT(WEEK FROM ");
                                visitor.Visit(methodCall.Arguments[0]);
                                operation.AppendText(")");
                                break;
                            case CastType.Integer:
                                operation.AppendText("CAST(");
                                visitor.Visit(methodCall.Arguments[0]);
                                operation.AppendText("AS INTEGER)");
                                break;
                            case CastType.Float:
                                operation.AppendText("CAST(");
                                visitor.Visit(methodCall.Arguments[0]);
                                operation.AppendText("AS FLOAT)");
                                break;
                            case CastType.Text:
                                operation.AppendText("CAST(");
                                visitor.Visit(methodCall.Arguments[0]);
                                operation.AppendText("AS TEXT)");
                                break;
                            case CastType.Ticks:
                                operation.AppendText("(EXTRACT(EPOCH FROM");
                                visitor.Visit(methodCall.Arguments[0]);
                                operation.AppendText(") * 10000000)");
                            break;
                            case CastType.Vector:
                                operation.AppendText("CAST(");
                                visitor.Visit(methodCall.Arguments[0]);
                                operation.AppendText("AS vector)");
                            break;
                            default:
                                throw new ArgumentException("Invalid cast target type");
                        }
                        return node;
                    case "Least":
                        operation.AppendText("LEAST(");
                        visitor.Visit(methodCall.Arguments[0]);
                        operation.AppendText(")");
                        return node;
                    case "Greatest":
                        operation.AppendText("GREATEST(");
                        visitor.Visit(methodCall.Arguments[0]);
                        operation.AppendText(")");
                        return node;
                    case "Any":
                        operation.AppendText("ANY_VALUE(");
                        visitor.Visit(methodCall.Arguments[0]);
                        operation.AppendText(")");
                    break;
                }
            }
        }

        return base.Visit(visitor, node, operation);
    }

    void AppendCast(CastToken cast, IOperationPreparator preparator, Func<Type, EntityDescriptor> descriptorgetter, string tablealias) {
        switch (cast.Type) {
            case CastType.Date:
                preparator.AppendText("CAST(");
                Append(cast.Field, preparator, descriptorgetter, tablealias);
                preparator.AppendText("AS date)");
                break;
            case CastType.DateTime:
                preparator.AppendText("CAST(");
                Append(cast.Field, preparator, descriptorgetter, tablealias);
                preparator.AppendText("AS timestamp)");
                break;
            case CastType.Year:
                preparator.AppendText("EXTRACT(YEAR FROM ");
                Append(cast.Field, preparator, descriptorgetter, tablealias);
                preparator.AppendText(")");
                break;
            case CastType.Month:
                preparator.AppendText("EXTRACT(MONTH FROM ");
                Append(cast.Field, preparator, descriptorgetter, tablealias);
                preparator.AppendText(")");
                break;
            case CastType.DayOfMonth:
                preparator.AppendText("EXTRACT(DAY FROM ");
                Append(cast.Field, preparator, descriptorgetter, tablealias);
                preparator.AppendText(")");
                break;
            case CastType.Hour:
                preparator.AppendText("EXTRACT(HOUR FROM ");
                Append(cast.Field, preparator, descriptorgetter, tablealias);
                preparator.AppendText(")");
                break;
            case CastType.Minute:
                preparator.AppendText("EXTRACT(MINUTE FROM ");
                Append(cast.Field, preparator, descriptorgetter, tablealias);
                preparator.AppendText(")");
                break;
            case CastType.Second:
                preparator.AppendText("EXTRACT(SECOND FROM ");
                Append(cast.Field, preparator, descriptorgetter, tablealias);
                preparator.AppendText(")");
                break;
            case CastType.DayOfYear:
                preparator.AppendText("EXTRACT(DOY FROM ");
                Append(cast.Field, preparator, descriptorgetter, tablealias);
                preparator.AppendText(")");
                break;
            case CastType.DayOfWeek:
                preparator.AppendText("EXTRACT(DOW FROM ");
                Append(cast.Field, preparator, descriptorgetter, tablealias);
                preparator.AppendText(")");
                break;
            case CastType.WeekOfYear:
                preparator.AppendText("EXTRACT(WEEK FROM ");
                Append(cast.Field, preparator, descriptorgetter, tablealias);
                preparator.AppendText(")");
                break;
            case CastType.Integer:
                preparator.AppendText("CAST(");
                Append(cast.Field, preparator, descriptorgetter, tablealias);
                preparator.AppendText("AS INTEGER)");
                break;
            case CastType.Float:
                preparator.AppendText("CAST(");
                Append(cast.Field, preparator, descriptorgetter, tablealias);
                preparator.AppendText("AS FLOAT)");
                break;
            case CastType.Text:
                preparator.AppendText("CAST(");
                Append(cast.Field, preparator, descriptorgetter, tablealias);
                preparator.AppendText("AS TEXT)");
                break;
            case CastType.Vector:
                preparator.AppendText("CAST(");
                Append(cast.Field, preparator, descriptorgetter, tablealias);
                preparator.AppendText("AS vector)");
            break;
            default:
                throw new ArgumentException("Invalid cast target type");
        }
    }

    void AppendLimit(LimitField limit, IOperationPreparator preparator, Func<Type, EntityDescriptor> descriptorgetter, string tablealias) {
        if(limit.Limit!=null)
            preparator.AppendText("LIMIT").AppendField(limit.Limit, this, descriptorgetter, tablealias);
        if(limit.Offset!=null)
            preparator.AppendText("OFFSET").AppendField(limit.Offset, this, descriptorgetter, tablealias);
    }

    /// <summary>
    /// appends a database function to an <see cref="OperationPreparator"/>
    /// </summary>
    /// <param name="function">function to be executed</param>
    /// <param name="preparator">operation to append function to</param>
    /// <param name="descriptorgetter">function used to get <see cref="EntityDescriptor"/>s for types</param>
    /// <param name="tablealias">alias to use when referencing tables</param>
    public void AppendFunction(DBFunction function, IOperationPreparator preparator, Func<Type, EntityDescriptor> descriptorgetter, string tablealias) {
        switch(function.Type) {
            case DBFunctionType.Random:
                preparator.AppendText("RANDOM()");
                break;
            case DBFunctionType.Count:
                preparator.AppendText("COUNT(*)");
                break;
            case DBFunctionType.RowID:
                preparator.AppendText("OID");
                break;
            case DBFunctionType.Length:
                preparator.AppendText("char_length(");
                CriteriaVisitor.GetCriteriaText(function.Parameter, descriptorgetter, this, preparator);
                preparator.AppendText(")");
                break;
            case DBFunctionType.All:
                preparator.AppendText("*");
                break;
            default:
                throw new NotSupportedException($"Unsupported function {function.Type}");
        }
    }

    /// <summary>
    /// character used for parameters
    /// </summary>
    public override string Parameter => "@";

    /// <summary>
    /// parameter used when joining
    /// </summary>
    public override string JoinHint => "";

    /// <summary>
    /// character used to specify columns explicitely
    /// </summary>
    public override string ColumnIndicator => "\"";

    /// <inheritdoc />
    internal override bool DividesAsWhole(MethodInfo function, Type argument) {
        return function?.Name switch {
            nameof(DB.Floor) or nameof(DB.Ceiling) => false,
            nameof(DB.Sum) => argument == typeof(int) || argument == typeof(uint) || argument == typeof(short) || argument == typeof(ushort)
                              || argument == typeof(byte) || argument == typeof(sbyte) || argument == typeof(char),
            _ => argument != typeof(BigInteger)
        };
    }

    /// <summary>
    /// term used for like expression
    /// </summary>
    public override string LikeTerm => "ILIKE";

    /// <inheritdoc />
    public override string ExclusiveOrTerm => "#";

    /// <summary>
    /// method used to create a replace function
    /// </summary>
    /// <param name="preparator"> </param>
    /// <param name="value"></param>
    /// <param name="src"></param>
    /// <param name="target"></param>
    /// <param name="visitor"> </param>
    /// <returns></returns>
    public override void Replace(ExpressionVisitor visitor, IOperationPreparator preparator, Expression value, Expression src, Expression target) {
        preparator.AppendText("replace(");
        visitor.Visit(value);
        preparator.AppendText(",");
        visitor.Visit(src);
        preparator.AppendText(",");
        visitor.Visit(target);
        preparator.AppendText(")");
    }

    /// <inheritdoc />
    public override void DropView(IDBClient client, ViewDescriptor view) {
        IdentifierGuard.Qualified(view.Name, "table");
        client.NonQuery($"DROP VIEW IF EXISTS {view.Name} CASCADE");
    }

    /// <inheritdoc />
    public override void DropTable(IDBClient client, TableDescriptor entity) {
        IdentifierGuard.Qualified(entity.Name, "table");
        client.NonQuery($"DROP TABLE IF EXISTS {entity.Name} CASCADE");
    }

    /// <inheritdoc />
    public override void ToUpper(ExpressionVisitor visitor, IOperationPreparator preparator, Expression value) {
        preparator.AppendText("UPPER(");
        visitor.Visit(value);
        preparator.AppendText(")");
    }

    /// <inheritdoc />
    public override void ToLower(ExpressionVisitor visitor, IOperationPreparator preparator, Expression value) {
        preparator.AppendText("LOWER(");
        visitor.Visit(value);
        preparator.AppendText(")");
    }

    /// <inheritdoc />
    public override bool CheckIfTableExists(IDBClient db, string table, Transaction transaction = null) {
        return Converter.Convert<long>(db.Scalar(transaction, "SELECT count(*) FROM pg_class WHERE oid = " + RelationByName, table)) > 0;
    }

    /// <inheritdoc />
    public override async Task<bool> CheckIfTableExistsAsync(IDBClient db, string table, Transaction transaction = null) {
        return Converter.Convert<long>(await db.ScalarAsync(transaction, "SELECT count(*) FROM pg_class WHERE oid = " + RelationByName, table)) > 0;
    }

    /// <inheritdoc />
    public override bool IsTypeEqual(string lhs, string rhs) {
        lhs = GetDBType(lhs);
        rhs = GetDBType(rhs);
        return lhs == rhs;
    }

    /// <inheritdoc />
    public override bool IsColumnUnchanged(ColumnDescriptor existing, ColumnDescriptor target, string targetType) {
        bool typeUnchanged = IsTypeEqual(existing.Type, targetType)
                             || KeepsWiderColumn(existing.Type, targetType, target.PropertyType);
        return typeUnchanged && (existing.AutoIncrement || !target.AutoIncrement);
    }

    bool KeepsWiderColumn(string existingType, string targetType, Type propertyType) {
        if (propertyType == null)
            return false;

        string mappedType = GetDBType(propertyType);
        int mappedRank = IntegerRank(mappedType);
        return GetDBType(targetType) == mappedType
               && RequiredRank(Type.GetTypeCode(Nullable.GetUnderlyingType(propertyType) ?? propertyType)) > mappedRank
               && IntegerRank(GetDBType(existingType)) > mappedRank;
    }

    static int IntegerRank(string dbType) {
        return dbType switch {
            "int2" => 1,
            "int4" => 2,
            "int8" => 3,
            _ => 0
        };
    }

    static int RequiredRank(TypeCode propertyType) {
        return propertyType switch {
            TypeCode.UInt16 or TypeCode.Char => 2,
            TypeCode.UInt32 or TypeCode.Int64 => 3,
            TypeCode.UInt64 => 4,
            _ => 0
        };
    }

    /// <inheritdoc />
    public override string GetStoredIndexName(string table, string index) {
        string name = base.GetStoredIndexName(table, index).ToLowerInvariant();
        return name.Length > MaxIdentifierLength ? name.Substring(0, MaxIdentifierLength) : name;
    }

    /// <inheritdoc />
    public override void CreateView(IDBClient client, string name, string definition) {
        IdentifierGuard.Qualified(name, "table");
        base.CreateView(client, name, definition);
        if (client.Scalar("SELECT relkind::text FROM pg_class WHERE oid = " + RelationByName, name) as string == "v")
            client.NonQuery($"COMMENT ON VIEW {name} IS '{ViewFingerprint(definition)}'");
    }

    /// <inheritdoc />
    public override bool IsViewUnchanged(IDBClient client, ViewDescriptor view, string definition) {
        string comment = client.Scalar("SELECT obj_description(" + RelationByName + ", 'pg_class')", view.Name) as string;
        if (comment != null && comment.StartsWith(FingerprintPrefix, StringComparison.Ordinal))
            return comment == ViewFingerprint(definition);

        string body = new SchemaUpdater(null).GetViewCreationSql(definition);
        return body != null && base.IsViewUnchanged(client, view, body);
    }

    static string ViewFingerprint(string definition) {
        using SHA256 hash = SHA256.Create();
        return FingerprintPrefix + BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(definition.Replace("\r", "")))).Replace("-", "");
    }

    /// <inheritdoc />
    public override string GetVectorType(int dimensions) => $"vector({dimensions})";

    string StripLength(ReadOnlySpan<char> type) {
        int indexOf = type.IndexOf("[");
        if (indexOf < 0)
            return new(type);

        return new string(type[..indexOf]) + "[]";
    }
    
    /// <inheritdoc />
    public override string GetDBType(string type, int length=-1) {
        Match vector = vectorType.Match(type);
        if (vector.Success)
            return vector.Groups["dimensions"].Success ? GetVectorType(int.Parse(vector.Groups["dimensions"].Value)) : "vector";

        if (length == -1)
            type = StripLength(type);
        
        if (type.StartsWith("timestamp"))
            return "timestamp";
            
        switch(type) {
            case Types.DateTime:
                return "timestamp";
            case Types.Guid:
            case Types.String:
            case Types.Version:
            case Types.CharacterVarying:
                return "character varying";
            case Types.Int:
            case Types.Integer:
            case Types.UInt:
            case Types.UInt32:
            case Types.Int32:
            case Types.Int4:
                return "int4";
            case Types.Long:
            case Types.ULong:
            case Types.UInt64:
            case Types.Int64:
            case Types.BigInt:
            case Types.Int8:
                return "int8";
            case Types.Char:
            case Types.Byte:
            case Types.SByte:
            case Types.Short:
            case Types.UShort:
            case Types.UInt16:
            case Types.Int16:
            case Types.Int2:
            case Types.SmallInt:
                return "int2";
            case Types.Single:
            case Types.Float:
            case Types.Float4:
            case Types.SinglePrecision:
            case Types.Real:
                return "float4";
            case Types.Float8:
            case Types.Double:
            case Types.DoublePrecision:
                return "float8";
            case Types.Bool:
            case Types.Boolean:
                return "boolean";
            case Types.ByteA:
            case Types.ByteArray:
            case Types.Blob:
                return "bytea";
            case Types.Timespan:
                return "int8";
            case Types.Decimal:
            case Types.Numeric:
            case Types.BigInteger:
                return "decimal";
            case Types.NumericRange:
            case Types.IntRange:
            case Types.LongRange:
            case Types.DateRange:
                return type;
            case Types.SingleArray:
            case Types.RealArray:
            case Types.Float4Array:
                if(length>=0)
                    return $"real[{length}]";
                return "real[]";
            default:
                throw new InvalidOperationException($"unsupported type '{type}'");
        }
    }

    /// <summary>
    /// get db representation type
    /// </summary>
    /// <param name="type"></param>
    /// <returns></returns>
    public override Type GetDBRepresentation(Type type) {
        if(type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Nullable<>))
            type = Nullable.GetUnderlyingType(type);

        if(type.IsEnum)
            return typeof(int);
        if(type == typeof(TimeSpan))
            return typeof(long);
        if(type == typeof(Version))
            return typeof(string);
        if (type == typeof(Guid))
            return typeof(string);
        return type;
    }

    /// <inheritdoc />
    protected override string QuoteColumn(string column) {
        return $"\"{column}\"";
    }

    /// <summary>
    /// suffix to use when creating tables
    /// </summary>
    public override string CreateSuffix => null;

    /// <inheritdoc />
    public override void CreateColumn(OperationPreparator operation, EntityColumnDescriptor column) {
        operation.AppendText(MaskColumn(column.Name));
        ColumnType(operation, column);
        operation.AppendText(ColumnAttributes(column));
    }

    /// <inheritdoc />
    public override void CreateColumn(OperationPreparator operation, ColumnDescriptor column) {
        operation.AppendText(MaskColumn(column.Name));

        ColumnType(operation, column);
        operation.AppendText(ColumnAttributes(column));
    }

    IEnumerable<Schema> CreateSchemata(IDataReader reader) {
        using (reader) {
            while (reader.Read()) {
                yield return new() {
                                       Name = reader.GetString(0),
                                       Type = Converter.Convert<SchemaType>(reader.GetString(1))
                                   };
            }
        }
    }
        
    /// <inheritdoc />
    public override async Task<IEnumerable<Schema>> ListSchemataAsync(IDBClient client, PageOptions options = null, Transaction transaction = null) {
        string command = "SELECT table_name, 'table' as type FROM information_schema.tables WHERE table_schema = ANY (current_schemas(false)) UNION SELECT table_name, 'view' as type FROM information_schema.views WHERE table_schema = ANY (current_schemas(false))";
        if (options != null) {
            if (options.Items > 0)
                command += $" LIMIT {options.Items}";
            if (options.Offset > 0)
                command += $" OFFSET {options.Offset}";
        }
            
        IDataReader reader = await client.ReaderAsync(transaction, command);
        return CreateSchemata(reader);
    }

    void ColumnType(IOperationPreparator operation, ColumnDescriptor column) {
        string pgtype = column is EntityColumnDescriptor entitycolumn && !IsWideEnum(entitycolumn.Property.PropertyType)
                            ? EntityColumnType(entitycolumn)
                            : GetDBType(column.Type, column.Length);
        if(column.AutoIncrement) {
            if(pgtype == "int4")
                operation.AppendText("serial4");
            else if(pgtype == "int8")
                operation.AppendText("serial8");
            else
                throw new InvalidOperationException("Autoincrement with postgre only allowed with integer types");
        }
        else {
            operation.AppendText(pgtype);
        }
    }

    void ColumnType(OperationPreparator operation, EntityColumnDescriptor column) {
        if(column.AutoIncrement) {
            if(column.Property.PropertyType == typeof(int) || column.Property.PropertyType == typeof(uint))
                operation.AppendText("serial4");
            else if(column.Property.PropertyType == typeof(long) || column.Property.PropertyType == typeof(ulong))
                operation.AppendText("serial8");
            else
                throw new InvalidOperationException("Autoincrement with postgre only allowed with integer types");
        }
        else {
            operation.AppendText(EntityColumnType(column));
        }
    }

    string EntityColumnType(EntityColumnDescriptor column) {
        return VectorAttribute.GetColumnType(column.Property, this) ?? GetDBType(column.Property.PropertyType, SizeAttribute.GetLength(column.Property));
    }

    static bool IsWideEnum(Type type) {
        return type.IsEnum && Type.GetTypeCode(type) is TypeCode.Int64 or TypeCode.UInt64;
    }

    string ColumnAttributes(ColumnDescriptor column) {
        StringBuilder builder = new();
        if(column.PrimaryKey)
            builder.Append(" PRIMARY KEY");
        if(column.IsUnique)
            builder.Append(" UNIQUE");
        if(column.NotNull)
            builder.Append(" NOT NULL");

        if(column.DefaultValue != null) {
            string text = IdentifierGuard.Default(column.DefaultValue);
            builder.Append(" DEFAULT ");
            builder.Append('\'').Append(text).Append('\'');
        }

        return builder.ToString();
    }

    /// <inheritdoc />
    public override async Task<SchemaType> GetSchemaTypeAsync(IDBClient client, string name, Transaction transaction = null) {
        (string schema, string table) = await ResolveTableAsync(client, name, transaction);
        long count = await new LoadOperation<PgView>(client, EntityDescriptor.Create, DB.Count()).Where(p => p.Name == table && p.Schema == schema).ExecuteScalarAsync<long>(transaction);
        if (count>0)
            return SchemaType.View;

        count = await new LoadOperation<PgColumn>(client, EntityDescriptor.Create, DB.Count()).Where(c => c.Table == table && c.Schema == schema).ExecuteScalarAsync<long>(transaction);
        if (count > 0)
            return SchemaType.Table;
            

        throw new SchemaException($"Schema '{name}' not found in database");
    }

    /// <inheritdoc />
    public override void AddColumn(OperationPreparator preparator, ColumnDescriptor column) {
        preparator.AppendText("ADD COLUMN");
        CreateColumn(preparator, column);
    }

    /// <inheritdoc />
    public override void DropColumn(OperationPreparator preparator, string column) {
        preparator.AppendText("DROP COLUMN").AppendText(MaskColumn(column)).AppendText("CASCADE");
    }

    /// <inheritdoc />
    public override void AlterColumn(OperationPreparator preparator, ColumnDescriptor column) {
        preparator.AppendText("ALTER COLUMN");
        preparator.AppendText(MaskColumn(column.Name));
        preparator.AppendText("TYPE");
        if(column is EntityColumnDescriptor entitycolumn && IsWideEnum(Nullable.GetUnderlyingType(entitycolumn.Property.PropertyType) ?? entitycolumn.Property.PropertyType))
            preparator.AppendText("int8");
        else ColumnType(preparator, column);
    }

    /// <inheritdoc />
    public override void ReturnID(OperationPreparator preparator, ColumnDescriptor idcolumn) {
        preparator.AppendText($"RETURNING {MaskColumn(idcolumn.Name)}");
    }

    /// <inheritdoc />
    public override bool MustRecreateTable(string[] obsolete, EntityColumnDescriptor[] altered, EntityColumnDescriptor[] missing, TableDescriptor tableschema, EntityDescriptor entityschema) {
        return false;
    }

    /// <inheritdoc />
    public override bool MustRecreateTable(string[] obsolete, ColumnDescriptor[] altered, ColumnDescriptor[] missing, TableSchema tableschema, TableSchema entityschema) {
        return false;
    }

    /// <inheritdoc />
    public override async Task<string> GenerateCreateStatement(IDBClient client, string table) {
        IdentifierGuard.Qualified(table, "table");

        string template;
        Stream templateStream = typeof(PostgreInfo).Assembly.GetManifestResourceStream("Pooshit.Ocelot.Info.Postgre.createstatement.sql");
        if (templateStream == null)
            throw new InvalidOperationException("Statement template resource not found");

        using (StreamReader reader = new(templateStream))
            template = await reader.ReadToEndAsync();

        string createStatement = Converter.Convert<string>(await client.ScalarAsync(template, table));
        return createStatement.ProcessCreateStatement();
    }
    
    static void ApplyFormattedTypes(IReadOnlyDictionary<string, ColumnDescriptor> columns, IDataReader reader) {
        using (reader) {
            while (reader.Read()) {
                if (columns.TryGetValue(reader.GetString(0), out ColumnDescriptor column) && column.Type == UserDefinedType)
                    column.Type = reader.GetString(1);
            }
        }
    }

    static bool HasUserDefinedType(Dictionary<string, ColumnDescriptor> columns) => columns.Values.Any(c => c.Type == UserDefinedType);

    static (string Schema, string Name) ReadTableName(IDataReader reader, string name) {
        using (reader)
            return reader.Read() ? (reader.GetString(0), reader.GetString(1)) : (null, name);
    }

    static (string Schema, string Name) ResolveTable(IDBClient client, string name) {
        return ReadTableName(client.Reader(null, ResolveTableQuery, (IEnumerable<object>)new object[] { name }), name);
    }

    static async Task<(string Schema, string Name)> ResolveTableAsync(IDBClient client, string name, Transaction transaction) {
        return ReadTableName(await client.ReaderAsync(transaction, ResolveTableQuery, (IEnumerable<object>)new object[] { name }), name);
    }

    static HashSet<string> ReadNames(IDataReader reader) {
        HashSet<string> names = new();
        using (reader) {
            while (reader.Read())
                names.Add(reader.GetString(0));
        }

        return names;
    }

    static ColumnDescriptor CreateColumnDescriptor(PgColumn column) {
        return new(column.Column) {
            Type = column.DataType == "ARRAY" ? column.ItemType.Substring(1) + "[]" : column.DataType,
            NotNull = column.IsNullable == "NO",
            AutoIncrement = column.Default?.StartsWith("nextval") ?? column.IsIdentity == "YES"
        };
    }

    static void ApplyIndex(PgIndex index, string indexPrefix, IReadOnlyDictionary<string, ColumnDescriptor> columns, HashSet<string> uniqueConstraints, List<UniqueDescriptor> uniques, List<IndexDescriptor> indices) {
        Match match = Regex.Match(index.Definition, "^CREATE (?<unique>UNIQUE )?INDEX (?<name>[^ ]+) ON (?<table>[^ ]+)( USING (?<type>[a-zA-Z]+))? \\((?<columns>.+)\\)");
        if(!match.Success)
            return;

        string[] columnnames = match.Groups["columns"].Value.Split(',').Select(c => c.Trim().Trim('"')).ToArray();
        if(Regex.IsMatch(index.Name, "_pkey[0-9]*$")) {
            foreach(string column in columnnames) {
                if(columns.TryGetValue(column, out ColumnDescriptor desc))
                    desc.PrimaryKey = true;
            }
        }
        else if(match.Groups["unique"].Success) {
            if(!uniqueConstraints.Contains(index.Name))
                return;

            if(columnnames.Length == 1) {
                if(columns.TryGetValue(columnnames[0], out ColumnDescriptor desc))
                    desc.IsUnique = true;
            }
            uniques.Add(new(index.Name, columnnames));
        }
        else if(index.Name.StartsWith(indexPrefix, StringComparison.Ordinal))
            indices.Add(new(index.Name.Substring(indexPrefix.Length), columnnames, match.Groups["type"].Value) {
                IsPartial = index.Definition.Contains(" WHERE ")
            });
    }

    /// <inheritdoc />
    public override SchemaDescriptor GetSchema(IDBClient client, string name) {
        (string schema, string table) = ResolveTable(client, name);
        PgView view = new LoadOperation<PgView>(client, EntityDescriptor.Create, DB.All).Where(p => p.Name == table && p.Schema == schema).ExecuteEntity();
        if (view != null)
            return new ViewDescriptor(name) {
                SQL = view.Definition
            };

        Dictionary<string, ColumnDescriptor> columns = new();
        foreach(PgColumn column in new LoadOperation<PgColumn>(client, EntityDescriptor.Create, DB.All).Where(c => c.Table == table && c.Schema == schema).ExecuteEntities())
            columns[column.Column] = CreateColumnDescriptor(column);

        if (HasUserDefinedType(columns))
            ApplyFormattedTypes(columns, client.Reader(null, FormattedTypesQuery, (IEnumerable<object>)new object[] { name }));

        HashSet<string> uniqueConstraints = ReadNames(client.Reader(null, UniqueConstraintsQuery, (IEnumerable<object>)new object[] { name }));
        string indexPrefix = GetStoredIndexName(table, "");
        List<UniqueDescriptor> uniques = [];
        List<IndexDescriptor> indices = [];
        foreach(PgIndex index in new LoadOperation<PgIndex>(client, EntityDescriptor.Create, DB.All).Where(i => i.Table == table && i.Schema == schema).ExecuteEntities())
            ApplyIndex(index, indexPrefix, columns, uniqueConstraints, uniques, indices);

        return new TableDescriptor(name) {
                                             Columns = columns.Values.ToArray(),
                                             Uniques = uniques.ToArray(),
                                             Indices = indices.ToArray()
                                         };
    }

    /// <inheritdoc />
    public override async Task<Schema> GetSchemaAsync(IDBClient client, string name, Transaction transaction=null) {
        (string schema, string table) = await ResolveTableAsync(client, name, transaction);
        PgView view = await new LoadOperation<PgView>(client, EntityDescriptor.Create, DB.All).Where(p => p.Name == table && p.Schema == schema).ExecuteEntityAsync(transaction);
        if (view != null)
            return new ViewSchema {
                Name = name,
                Definition = view.Definition
            };

        Dictionary<string, ColumnDescriptor> columns = new();
        await foreach (PgColumn column in new LoadOperation<PgColumn>(client, EntityDescriptor.Create, DB.All).Where(c => c.Table == table && c.Schema == schema).ExecuteEntitiesAsync(transaction))
            columns[column.Column] = CreateColumnDescriptor(column);

        if (HasUserDefinedType(columns))
            ApplyFormattedTypes(columns, await client.ReaderAsync(transaction, FormattedTypesQuery, (IEnumerable<object>)new object[] { name }));

        HashSet<string> uniqueConstraints = ReadNames(await client.ReaderAsync(transaction, UniqueConstraintsQuery, (IEnumerable<object>)new object[] { name }));
        string indexPrefix = GetStoredIndexName(table, "");
        List<UniqueDescriptor> uniques = [];
        List<IndexDescriptor> indices = [];
        await foreach(PgIndex index in new LoadOperation<PgIndex>(client, EntityDescriptor.Create, DB.All).Where(i => i.Table == table && i.Schema == schema).ExecuteEntitiesAsync(transaction))
            ApplyIndex(index, indexPrefix, columns, uniqueConstraints, uniques, indices);

        return new TableSchema {
                                   Name = name,
                                   Columns = [.. columns.Values],
                                   Unique = [.. uniques],
                                   Index = [.. indices]
        };
    }

    /// <inheritdoc />
    public override Task Truncate(IDBClient client, string table, TruncateOptions options = null) {
        IdentifierGuard.Qualified(table, "table");
        if (options?.ResetIdentity ?? false)
            return client.NonQueryAsync(options.Transaction, $"TRUNCATE {MaskColumn(table)} RESTART IDENTITY");
        return client.NonQueryAsync(options?.Transaction,$"TRUNCATE {MaskColumn(table)}");
    }
        
    /// <inheritdoc />
    public override void CreateParameter(IDbCommand command, object parameterValue) {
        IDbDataParameter parameter = command.CreateParameter();
        parameter.ParameterName = Parameter + (command.Parameters.Count + 1);
        if (parameterValue is StreamParameter streamParameter) {
            streamParameter.Validate(true);
            parameter.DbType = DbType.Binary;
            parameter.Value = streamParameter.Stream;
        }
        else if (parameterValue == null || parameterValue == DBNull.Value)
            parameter.Value = DBNull.Value;
        else if (parameterValue is Range<BigInteger> numericRange)
            parameter.Value = Activator.CreateInstance(bigIntRangeType, numericRange.Lower, numericRange.LowerInclusive, numericRange.Upper, numericRange.UpperInclusive);
        else if(parameterValue is Range<int> intRange)
            parameter.Value = Activator.CreateInstance(intRangeType, intRange.Lower, intRange.LowerInclusive, intRange.Upper, intRange.UpperInclusive);
        else if(parameterValue is Range<long> longRange)
            parameter.Value = Activator.CreateInstance(longRangeType, longRange.Lower, longRange.LowerInclusive, longRange.Upper, longRange.UpperInclusive);
        else if(parameterValue is Range<DateTime> dateRange)
            parameter.Value = Activator.CreateInstance(dateRangeType, dateRange.Lower, dateRange.LowerInclusive, dateRange.Upper, dateRange.UpperInclusive);
        else if(parameterValue is Array array) {
            Type elementType = array.GetType().GetElementType();
            Type dbType = GetDBRepresentation(elementType);
            if (dbType != elementType) {
                Array convertedArray = Array.CreateInstance(dbType, array.Length);
                for (int i = 0; i < array.Length; ++i)
                    convertedArray.SetValue(Converter.Convert(array.GetValue(i), dbType), i);
                    
                parameter.Value = convertedArray;
            }
            else parameter.Value =Converter.Convert(parameterValue, GetDBRepresentation(parameterValue.GetType()));
        }
        else parameter.Value = Converter.Convert(parameterValue, GetDBRepresentation(parameterValue.GetType())); 

        command.Parameters.Add(parameter);
    }

    /// <inheritdoc />
    public override void CreateInFragment(Expression lhs, Expression rhs, IOperationPreparator preparator, Func<Expression, Expression> visitor) {
        if (rhs is NewArrayExpression { NodeType: ExpressionType.NewArrayInit, Expressions.Count: > 1 }) {
            preparator.AppendText("(");
            visitor(lhs);
            preparator.AppendText(") IN(");
        }
        else {
            visitor(lhs);
            preparator.AppendText("= ANY(");
        }

        visitor(rhs);
        preparator.AppendText(")");
    }

    /// <inheritdoc />
    public override void CreateRangeContainsFragment(Expression lhs, Expression rhs, IOperationPreparator preparator, Func<Expression, Expression> visitor) {
        visitor(lhs);
        preparator.AppendText("@>");
        visitor(rhs);
    }

    /// <inheritdoc />
    public override void CreateMatchFragment(Expression value, Expression pattern, IOperationPreparator preparator, Func<Expression, Expression> visitor) {
        visitor(value);
        preparator.AppendText("~");
        visitor(pattern);
    }

    /// <inheritdoc />
    public override object GenerateDefault(string type) {
        switch(type.ToLower()) {
            case "int8":
            case "serial8":
            case "bigint":
            case "bigserial":
                return 0L;
            case "float4":
            case "real":
                return 0.0f;
            case "float8":
            case "double":
            case "double precision":
                return 0.0;
            case "decimal":
            case "numeric":
                return 0.0m;
            case "int4":
            case "serial4":
            case "int":
            case "integer":
            case "serial":
                return 0;
            case "int2":
                return (short)0;
            case "timestamp":
            case "timestamp without time zone":
            case "timestamp with time zone":
                return new DateTime(1970, 01, 01);
            case "time":
            case "time with time zone":
            case "time without time zone":
                return new TimeSpan(0);
            case "character varying":
                return "";
            case "boolean":
                return false;
            case "bytea":
                return Array.Empty<byte>();
            default:
                return 0;
        }
    }

    // TODO: deactivated for now, leads to bugs
    /// <inheritdoc />
    public override bool PreparationSupported => false;

    Range<BigInteger> ToBigIntegerRange(object value) {
        if ((bool)emptyDecimal.GetValue(value) || (bool)lowerInfiniteDecimal.GetValue(value) || (bool)upperInfiniteDecimal.GetValue(value))
            return null;

        return new((BigInteger)lowerDecimal.GetValue(value), (BigInteger)upperDecimal.GetValue(value)) {
            LowerInclusive = (bool)lowerInclusiveDecimal.GetValue(value),
            UpperInclusive = (bool)upperInclusiveDecimal.GetValue(value)
        };
    }

    /// <inheritdoc />
    public override object ValueFromReader(Reader reader, int ordinal, Type type) {
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Range<>)) {
            object value;
            if (type == typeof(Range<BigInteger>))
                return ToBigIntegerRange(reader.GetValue(ordinal, decimalRangeType));

            if (type == typeof(Range<int>)) {
                value = reader.GetValue(ordinal);
                return new Range<int>((int)lowerInt.GetValue(value),
                                      (int)upperInt.GetValue(value)) {
                                                                         LowerInclusive = (bool)lowerInclusiveInt.GetValue(value),
                                                                         UpperInclusive = (bool)upperInclusiveInt.GetValue(value)
                                                                     };
            }

            if (type == typeof(Range<long>)) {
                value = reader.GetValue(ordinal);
                return new Range<long>((long)lowerLong.GetValue(value),
                                       (long)upperLong.GetValue(value)) {
                                                                            LowerInclusive = (bool)lowerInclusiveLong.GetValue(value),
                                                                            UpperInclusive = (bool)upperInclusiveLong.GetValue(value)
                                                                        };
            }

            if (type == typeof(Range<DateTime>)) {
                value = reader.GetValue(ordinal);
                return new Range<DateTime>((DateTime)lowerDate.GetValue(value),
                                           (DateTime)upperDate.GetValue(value)) {
                                                                                    LowerInclusive = (bool)lowerInclusiveDate.GetValue(value),
                                                                                    UpperInclusive = (bool)upperInclusiveDate.GetValue(value)
                                                                                };
            }
        }
        return base.ValueFromReader(reader, ordinal, type);
    }

    /// <inheritdoc />
    public override async Task<object> ValueFromReaderAsync(Reader reader, int ordinal, Type type) {
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Range<>)) {
            object value;
            if (type == typeof(Range<BigInteger>))
                return ToBigIntegerRange(reader.GetValue(ordinal, decimalRangeType));

            if (type == typeof(Range<int>)) {
                value = reader.GetValue(ordinal);
                return new Range<int>((int)lowerInt.GetValue(value),
                                      (int)upperInt.GetValue(value)) {
                                                                         LowerInclusive = (bool)lowerInclusiveInt.GetValue(value),
                                                                         UpperInclusive = (bool)upperInclusiveInt.GetValue(value)
                                                                     };
            }

            if (type == typeof(Range<long>)) {
                value = reader.GetValue(ordinal);
                return new Range<long>((long)lowerLong.GetValue(value),
                                       (long)upperLong.GetValue(value)) {
                                                                            LowerInclusive = (bool)lowerInclusiveLong.GetValue(value),
                                                                            UpperInclusive = (bool)upperInclusiveLong.GetValue(value)
                                                                        };
            }

            if (type == typeof(Range<DateTime>)) {
                value = reader.GetValue(ordinal);
                return new Range<DateTime>((DateTime)lowerDate.GetValue(value),
                                           (DateTime)upperDate.GetValue(value)) {
                                                                                    LowerInclusive = (bool)lowerInclusiveDate.GetValue(value),
                                                                                    UpperInclusive = (bool)upperInclusiveDate.GetValue(value)
                                                                                };
            }
        }

        return await base.ValueFromReaderAsync(reader, ordinal, type);
    }

    /// <inheritdoc />
    public override void CreateIndexTypeFragment(StringBuilder commandBuilder, string type) {
        if (string.IsNullOrEmpty(type))
            return;
        IdentifierGuard.Simple(type, "index type");
        commandBuilder.Append(" USING ").Append(type);
    }
}

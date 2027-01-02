using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Clients.Tables;
using Pooshit.Ocelot.Entities.Descriptors;
using Pooshit.Ocelot.Entities.Operations.Expressions;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Fields;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Tokens;
using Pooshit.Ocelot.Tokens.Partitions;
using Pooshit.Ocelot.Tokens.Values;

namespace Pooshit.Ocelot.Entities.Operations;

/// <summary>
/// operation used to load values of an entity based on a join operation
/// </summary>
/// <typeparam name="TLoad">type of initially loaded entity</typeparam>
/// <typeparam name="TJoin">type of joined entity</typeparam>
public class LoadOperation<TLoad, TJoin> : LoadOperation<TLoad> {
    readonly JoinOperation join;

    internal LoadOperation(LoadOperation<TLoad> origin)
        : base(origin) {
        join = origin.JoinOperations[^1];
    }

    /// <summary>
    /// adds criterias for the operation, combined with earlier ones by AND
    /// </summary>
    /// <param name="criterias"></param>
    /// <returns></returns>
    public LoadOperation<TLoad, TJoin> Where(Expression<Func<TLoad, TJoin, bool>> criterias) {
        Criterias = ConjunctionExpression.Combine(Criterias, JoinPredicateExpression.Bind(criterias, join));
        return this;
    }

    /// <summary>
    /// specifies an order
    /// </summary>
    /// <param name="fields"></param>
    /// <returns></returns>
    public new LoadOperation<TLoad, TJoin> OrderBy(params OrderByCriteria[] fields) {
        base.OrderBy(fields);
        return this;
    }

    /// <summary>
    /// groups the results by the specified fields
    /// </summary>
    /// <param name="fields"></param>
    /// <returns></returns>
    public new LoadOperation<TLoad, TJoin> GroupBy(params IDBField[] fields) {
        base.GroupBy(fields);
        return this;
    }

    /// <summary>
    /// specifies a limited number of rows to return
    /// </summary>
    /// <param name="limit"></param>
    /// <returns></returns>
    public LoadOperation<TLoad, TJoin> Limit(int limit) {
        base.Limit(limit);
        return this;
    }

    /// <summary>
    /// adds having criterias for the operation, combined with earlier ones by AND
    /// </summary>
    /// <param name="criterias"></param>
    /// <returns></returns>
    public LoadOperation<TLoad, TJoin> Having(Expression<Func<TLoad, TJoin, bool>> criterias) {
        Havings = ConjunctionExpression.Combine(Havings, JoinPredicateExpression.Bind(criterias, join));
        return this;
    }

}

/// <summary>
/// operation used to load values of an entity
/// </summary>
/// <typeparam name="T">type of entity of which to load values</typeparam>
public class LoadOperation<T> : IDatabaseOperation {
    readonly IDBClient dbclient;
    readonly Func<Type, EntityDescriptor> descriptorgetter;
    readonly List<IDBField> columns= [];
    OrderByCriteria[] orderbycriterias;
    readonly List<IDBField> groupbycriterias= [];
    readonly List<JoinOperation> joinoperations = [];
    bool distinct;
    string alias;
    readonly List<CommonTableExpression> expressions = [];
    readonly List<IDatabaseOperation> unions= [];
    IDatabaseOperation from;

    /// <summary>
    /// creates a new <see cref="LoadOperation{T}"/>
    /// </summary>
    /// <param name="origin">operation of which to copy existing specifications</param>
    internal LoadOperation(LoadOperation<T> origin)
        : this(origin.dbclient, origin.descriptorgetter, origin.columns) {
        orderbycriterias = origin.orderbycriterias;
        groupbycriterias = origin.groupbycriterias;
        joinoperations = origin.joinoperations;
        LimitStatement = origin.LimitStatement;
        Criterias = origin.Criterias;
        Havings = origin.Havings;
        distinct = origin.distinct;
        alias = origin.alias;
        expressions.AddRange(origin.expressions);
        unions.AddRange(origin.unions);
        from = origin.from;
    }

    /// <summary>
    /// creates a new <see cref="LoadOperation{T}"/>
    /// </summary>
    /// <param name="dbclient"> </param>
    /// <param name="fields">fields to load</param>
    /// <param name="descriptorgetter"></param>
    public LoadOperation(IDBClient dbclient, Func<Type, EntityDescriptor> descriptorgetter, params Expression<Func<T, object>>[] fields) {
        this.descriptorgetter = descriptorgetter;
        this.dbclient = dbclient;
        columns.AddRange(fields.Select(EntityField.Create));
    }

    /// <summary>
    /// creates a new <see cref="LoadOperation{T}"/>
    /// </summary>
    /// <param name="dbclient">client used for database access</param>
    /// <param name="fields">fields to load</param>
    /// <param name="descriptorgetter">func used to retrieve entity models</param>
    public LoadOperation(IDBClient dbclient, Func<Type, EntityDescriptor> descriptorgetter, params IDBField[] fields) {
        this.descriptorgetter = descriptorgetter;
        this.dbclient = dbclient;
        columns.AddRange(fields);
    }

    /// <summary>
    /// creates a new <see cref="LoadOperation{T}"/>
    /// </summary>
    /// <param name="dbclient">client used for database access</param>
    /// <param name="fields">fields to load</param>
    /// <param name="descriptorgetter">func used to retrieve entity models</param>
    public LoadOperation(IDBClient dbclient, Func<Type, EntityDescriptor> descriptorgetter, IEnumerable<IDBField> fields) {
        this.descriptorgetter = descriptorgetter;
        this.dbclient = dbclient;
        columns.AddRange(fields);
    }

    /// <summary>
    /// limit to use when loading
    /// </summary>
    protected LimitField LimitStatement { get; set; }

    /// <summary>
    /// operations to join
    /// </summary>
    protected internal List<JoinOperation> JoinOperations => joinoperations;

    /// <summary>
    /// criterias to use when loading
    /// </summary>
    protected Expression Criterias { get; set; }

    /// <summary>
    /// having criterias
    /// </summary>
    protected Expression Havings { get; set; }

    /// <summary>
    /// loads entities using the operation
    /// </summary>
    /// <returns></returns>
    public Clients.Tables.DataTable Execute(params object[] parameters) {
        return Prepare(false).Execute(parameters);
    }

    /// <summary>
    /// loads entities using the operation
    /// </summary>
    /// <returns></returns>
    public Clients.Tables.DataTable Execute(Transaction transaction, params object[] parameters) {
        return Prepare(false).Execute(transaction, parameters);
    }

    /// <summary>
    /// loads entities using the operation
    /// </summary>
    /// <returns></returns>
    public Task<Clients.Tables.DataTable> ExecuteAsync(params object[] parameters) {
        return Prepare(false).ExecuteAsync(parameters);
    }

    /// <summary>
    /// loads entities using the operation
    /// </summary>
    /// <returns></returns>
    public Task<Clients.Tables.DataTable> ExecuteAsync(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteAsync(transaction, parameters);
    }

    /// <summary>
    /// loads a value using the operation
    /// </summary>
    /// <typeparam name="TScalar">type of scalar to return</typeparam>
    /// <returns>resulting scalar of operation</returns>
    public TScalar ExecuteScalar<TScalar>(params object[] parameters) {
        return Prepare(false).ExecuteScalar<TScalar>(parameters);
    }

    /// <summary>
    /// loads a value using the operation
    /// </summary>
    /// <typeparam name="TScalar">type of scalar to return</typeparam>
    /// <param name="transaction">transaction to use (optional)</param>
    /// <param name="parameters">parameters for command</param>
    /// <returns>resulting scalar of operation</returns>
    public TScalar ExecuteScalar<TScalar>(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteScalar<TScalar>(transaction, parameters);
    }

    /// <summary>
    /// loads a value using the operation
    /// </summary>
    /// <typeparam name="TScalar">type of scalar to return</typeparam>
    /// <returns>resulting scalar of operation</returns>
    public Task<TScalar> ExecuteScalarAsync<TScalar>(params object[] parameters) {
        return Prepare(false).ExecuteScalarAsync<TScalar>(parameters);
    }

    /// <summary>
    /// loads a value using the operation
    /// </summary>
    /// <typeparam name="TScalar">type of scalar to return</typeparam>
    /// <param name="transaction">transaction to use (optional)</param>
    /// <param name="parameters">parameters for command</param>
    /// <returns>resulting scalar of operation</returns>
    public Task<TScalar> ExecuteScalarAsync<TScalar>(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteScalarAsync<TScalar>(transaction, parameters);
    }

    /// <summary>
    /// loads several values using the operation
    /// </summary>
    /// <typeparam name="TScalar">type of resulting set values</typeparam>
    /// <returns>resultset of operation</returns>
    public IEnumerable<TScalar> ExecuteSet<TScalar>(params object[] parameters) {
        return Prepare(false).ExecuteSet<TScalar>(parameters);
    }

    /// <summary>
    /// loads several values using the operation
    /// </summary>
    /// <typeparam name="TScalar">type of resulting set values</typeparam>
    /// <param name="transaction">transaction to use (optional)</param>
    /// <param name="parameters">parameters for command</param>
    /// <returns>resultset of operation</returns>
    public IEnumerable<TScalar> ExecuteSet<TScalar>(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteSet<TScalar>(transaction, parameters);
    }

    /// <summary>
    /// loads several values using the operation
    /// </summary>
    /// <typeparam name="TScalar">type of resulting set values</typeparam>
    /// <returns>resultset of operation</returns>
    public IAsyncEnumerable<TScalar> ExecuteSetAsync<TScalar>(params object[] parameters) {
        return Prepare(false).ExecuteSetAsync<TScalar>(parameters);
    }

    /// <summary>
    /// loads several values using the operation
    /// </summary>
    /// <typeparam name="TScalar">type of resulting set values</typeparam>
    /// <param name="transaction">transaction to use (optional)</param>
    /// <param name="parameters">parameters for command</param>
    /// <returns>resultset of operation</returns>
    public IAsyncEnumerable<TScalar> ExecuteSetAsync<TScalar>(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteSetAsync<TScalar>(transaction, parameters);
    }

    /// <summary>
    /// executes a query and stores the result in a custom result type
    /// </summary>
    /// <typeparam name="TType">type of result</typeparam>
    /// <param name="assignments">action used to assign values</param>
    /// <param name="parameters">parameters for command</param>
    /// <returns>enumeration of result types</returns>
    public IEnumerable<TType> ExecuteTypes<TType>(Func<Row, TType> assignments, params object[] parameters) {
        return Prepare(false).ExecuteTypes(assignments, parameters);
    }

    /// <summary>
    /// executes a query and stores the result in a custom result type
    /// </summary>
    /// <typeparam name="TType">type of result</typeparam>
    /// <param name="transaction">transaction to use for operation execution</param>
    /// <param name="assignments">action used to assign values</param>
    /// <param name="parameters">parameters for command</param>
    /// <returns>enumeration of result types</returns>
    public IEnumerable<TType> ExecuteTypes<TType>(Func<Row, TType> assignments, Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteTypes(transaction, assignments, parameters);
    }

    /// <summary>
    /// executes a query and stores the result in a custom result type
    /// </summary>
    /// <typeparam name="TType">type of result</typeparam>
    /// <param name="assignments">action used to assign values</param>
    /// <param name="parameters">parameters for command</param>
    /// <returns>enumeration of result types</returns>
    public Task<TType> ExecuteTypeAsync<TType>(Func<Row, TType> assignments, params object[] parameters) {
        return Prepare(false).ExecuteTypeAsync(assignments, parameters);
    }

    /// <summary>
    /// executes a query and stores the result in a custom result type
    /// </summary>
    /// <typeparam name="TType">type of result</typeparam>
    /// <param name="transaction">transaction to use for operation execution</param>
    /// <param name="assignments">action used to assign values</param>
    /// <param name="parameters">parameters for command</param>
    /// <returns>enumeration of result types</returns>
    public Task<TType> ExecuteTypeAsync<TType>(Func<Row, TType> assignments, Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteTypeAsync(transaction, assignments, parameters);
    }

    /// <summary>
    /// executes a query and stores the result in a custom result type
    /// </summary>
    /// <typeparam name="TType">type of result</typeparam>
    /// <param name="assignments">action used to assign values</param>
    /// <param name="parameters">parameters for command</param>
    /// <returns>enumeration of result types</returns>
    public IAsyncEnumerable<TType> ExecuteTypesAsync<TType>(Func<Row, TType> assignments, params object[] parameters) {
        return Prepare(false).ExecuteTypesAsync(assignments, parameters);
    }

    /// <summary>
    /// executes a query and stores the result in a custom result type
    /// </summary>
    /// <typeparam name="TType">type of result</typeparam>
    /// <param name="transaction">transaction to use for operation execution</param>
    /// <param name="assignments">action used to assign values</param>
    /// <param name="parameters">parameters for command</param>
    /// <returns>enumeration of result types</returns>
    public IAsyncEnumerable<TType> ExecuteTypesAsync<TType>(Func<Row, TType> assignments, Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteTypesAsync(transaction, assignments, parameters);
    }

    /// <summary>
    /// executes the operation and creates entities from the result
    /// </summary>
    /// <typeparam name="TEntity">type of entities to create</typeparam>
    /// <param name="transaction">transaction to use</param>
    /// <param name="parameters">parameters for execution</param>
    /// <returns>created entities</returns>
    public IEnumerable<TEntity> ExecuteEntities<TEntity>(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteEntities<TEntity>(transaction, parameters);
    }

    /// <summary>
    /// executes the operation and creates entities from the result
    /// </summary>
    /// <typeparam name="TEntity">type of entities to create</typeparam>
    /// <param name="transaction">transaction to use</param>
    /// <param name="parameters">parameters for execution</param>
    /// <returns>created entities</returns>
    public TEntity ExecuteEntity<TEntity>(Transaction transaction, params object[] parameters) {
        if (LimitStatement?.Limit == null)
            Limit(1);
        return Prepare(false).ExecuteEntity<TEntity>(transaction, parameters);
    }

    /// <summary>
    /// executes the operation and creates entities from the result
    /// </summary>
    /// <typeparam name="TEntity">type of entities to create</typeparam>
    /// <param name="transaction">transaction to use</param>
    /// <param name="parameters">parameters for execution</param>
    /// <returns>created entities</returns>
    public Task<TEntity> ExecuteEntityAsync<TEntity>(Transaction transaction, params object[] parameters) {
        if(LimitStatement?.Limit == null)
            Limit(1);
        return Prepare(false).ExecuteEntityAsync<TEntity>(transaction, parameters);
    }

    /// <summary>
    /// executes the operation and creates entities from the result
    /// </summary>
    /// <typeparam name="TEntity">type of entities to create</typeparam>
    /// <param name="transaction">transaction to use</param>
    /// <param name="parameters">parameters for execution</param>
    /// <returns>created entities</returns>
    public IAsyncEnumerable<TEntity> ExecuteEntitiesAsync<TEntity>(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteEntitiesAsync<TEntity>(transaction, parameters);
    }

    /// <summary>
    /// executes the operation and creates entities from the result
    /// </summary>
    /// <typeparam name="TEntity">type of entities to create</typeparam>
    /// <param name="parameters">parameters for execution</param>
    /// <returns>created entities</returns>
    public IAsyncEnumerable<TEntity> ExecuteEntitiesAsync<TEntity>(params object[] parameters) {
        return ExecuteEntitiesAsync<TEntity>(null, parameters);
    }

    /// <summary>
    /// executes the operation and creates entities from the result
    /// </summary>
    /// <typeparam name="TEntity">type of entities to create</typeparam>
    /// <param name="parameters">parameters for execution</param>
    /// <returns>created entities</returns>
    public IEnumerable<TEntity> ExecuteEntities<TEntity>(params object[] parameters) {
        return ExecuteEntities<TEntity>(null, parameters);
    }

    /// <summary>
    /// executes the operation and creates entities from the result
    /// </summary>
    /// <typeparam name="TEntity">type of entities to create</typeparam>
    /// <param name="parameters">parameters for execution</param>
    /// <returns>created entities</returns>
    public Task<TEntity> ExecuteEntityAsync<TEntity>(params object[] parameters) {
        return ExecuteEntityAsync<TEntity>(null, parameters);
    }

    /// <summary>
    /// executes the operation and creates entities from the result
    /// </summary>
    /// <typeparam name="TEntity">type of entities to create</typeparam>
    /// <param name="parameters">parameters for execution</param>
    /// <returns>created entities</returns>
    public TEntity ExecuteEntity<TEntity>(params object[] parameters) {
        return ExecuteEntity<TEntity>(null, parameters);
    }

    /// <summary>
    /// executes the operation and creates entities from the result
    /// </summary>
    /// <param name="transaction">transaction to use</param>
    /// <param name="parameters">parameters for execution</param>
    /// <returns>created entities</returns>
    public IEnumerable<T> ExecuteEntities(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteEntities<T>(transaction, parameters);
    }

    /// <summary>
    /// executes the operation and creates entities from the result
    /// </summary>
    /// <param name="transaction">transaction to use</param>
    /// <param name="parameters">parameters for execution</param>
    /// <returns>created entities</returns>
    public T ExecuteEntity(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteEntity<T>(transaction, parameters);
    }

    /// <summary>
    /// executes the operation and creates entities from the result
    /// </summary>
    /// <param name="transaction">transaction to use</param>
    /// <param name="parameters">parameters for execution</param>
    /// <returns>created entities</returns>
    public Task<T> ExecuteEntityAsync(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteEntityAsync<T>(transaction, parameters);
    }

    /// <summary>
    /// executes the operation and creates entities from the result
    /// </summary>
    /// <param name="transaction">transaction to use</param>
    /// <param name="parameters">parameters for execution</param>
    /// <returns>created entities</returns>
    public IAsyncEnumerable<T> ExecuteEntitiesAsync(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteEntitiesAsync<T>(transaction, parameters);
    }

    /// <summary>
    /// executes the operation and creates entities from the result
    /// </summary>
    /// <param name="parameters">parameters for execution</param>
    /// <returns>created entities</returns>
    public IAsyncEnumerable<T> ExecuteEntitiesAsync(params object[] parameters) {
        return ExecuteEntitiesAsync<T>(null, parameters);
    }

    /// <summary>
    /// executes the operation and creates entities from the result
    /// </summary>
    /// <param name="parameters">parameters for execution</param>
    /// <returns>created entities</returns>
    public IEnumerable<T> ExecuteEntities(params object[] parameters) {
        return ExecuteEntities<T>(null, parameters);
    }

    /// <summary>
    /// executes the operation and creates entities from the result
    /// </summary>
    /// <param name="parameters">parameters for execution</param>
    /// <returns>created entities</returns>
    public Task<T> ExecuteEntityAsync(params object[] parameters) {
        return ExecuteEntityAsync<T>(null, parameters);
    }

    /// <summary>
    /// executes the operation and creates entities from the result
    /// </summary>
    /// <param name="parameters">parameters for execution</param>
    /// <returns>created entities</returns>
    public T ExecuteEntity(params object[] parameters) {
        return ExecuteEntity<T>(null, parameters);
    }

    /// <summary>
    /// executes the operation returning a reader
    /// </summary>
    /// <param name="transaction">transaction to use</param>
    /// <param name="parameters">parameters for operation</param>
    /// <returns>reader to use to read command result</returns>
    public IDataReader ExecuteReader(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteReader(transaction, parameters);
    }

    /// <summary>
    /// executes the operation returning a reader
    /// </summary>
    /// <param name="parameters">parameters for operation</param>
    /// <returns>reader to use to read command result</returns>
    public IDataReader ExecuteReader(params object[] parameters) {
        return ExecuteReader(null, parameters);
    }

    /// <summary>
    /// executes the operation returning a reader
    /// </summary>
    /// <param name="transaction">transaction to use</param>
    /// <param name="parameters">parameters for operation</param>
    /// <returns>reader to use to read command result</returns>
    public Task<Reader> ExecuteReaderAsync(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteReaderAsync(transaction, parameters);
    }

    /// <summary>
    /// executes the operation returning a reader
    /// </summary>
    /// <param name="parameters">parameters for operation</param>
    /// <returns>reader to use to read command result</returns>
    public Task<Reader> ExecuteReaderAsync(params object[] parameters) {
        return ExecuteReaderAsync(null, parameters);
    }
    /// <summary>
    /// prepares the operation for execution
    /// </summary>
    /// <param name="dbPrepare">whether to prepare the statement at the database level</param>
    /// <returns>operation used to load data</returns>
    public PreparedLoadOperation<T> Prepare(bool dbPrepare) {
        OperationPreparator preparator = new();
        ((IDatabaseOperation)this).Prepare(preparator);
        return preparator.GetLoadValuesOperation<T>(dbclient, descriptorgetter, dbPrepare);
    }

    /// <summary>
    /// prepares the operation for execution
    /// </summary>
    /// <returns>operation used to load data</returns>
    public PreparedLoadOperation<T> Prepare() {
        return Prepare(true);
    }

    /// <summary>
    /// executes the operation with an arbitrary windowed aggregate expression injected into the projection,
    /// returning both the items and the windowed value without a second SQL round trip.
    /// </summary>
    /// <param name="windowedAggregate">the windowed aggregate to inject (e.g. <c>DB.CountOver()</c>, <c>DB.MaxOver(...)</c>)</param>
    /// <param name="cancellationToken">token used to cancel the operation</param>
    /// <returns>windowed result containing items and the aggregate value; on databases with multiple connections, items of a result with rows hold their connection until read to the end, or until an enumerator which has started reading them is disposed</returns>
    public Task<WindowResult<T, TWindow>> ExecuteWindowedAsync<TWindow>(WindowedAggregate windowedAggregate, CancellationToken cancellationToken = default) {
        return ExecuteWindowedAsync<TWindow>(null, windowedAggregate, cancellationToken);
    }

    /// <summary>
    /// executes the operation with an arbitrary windowed aggregate expression injected into the projection,
    /// returning both the items and the windowed value without a second SQL round trip.
    /// </summary>
    /// <param name="transaction">transaction to use (optional)</param>
    /// <param name="windowedAggregate">the windowed aggregate to inject (e.g. <c>DB.CountOver()</c>, <c>DB.MaxOver(...)</c>)</param>
    /// <param name="cancellationToken">token used to cancel the operation</param>
    /// <returns>windowed result containing items and the aggregate value; on databases with multiple connections, items of a result with rows hold their connection until read to the end, or until an enumerator which has started reading them is disposed</returns>
    public Task<WindowResult<T, TWindow>> ExecuteWindowedAsync<TWindow>(Transaction transaction, WindowedAggregate windowedAggregate, CancellationToken cancellationToken = default) {
        return Prepare(false).ExecuteWindowedAsync<TWindow>(transaction, windowedAggregate, cancellationToken);
    }

    /// <summary>
    /// executes the operation as a single-statement paged load, returning both the page items and the total matching count
    /// without a second SQL round trip. Sugar over <see cref="ExecuteWindowedAsync{TWindow}"/> using <c>DB.CountOver()</c>.
    /// </summary>
    /// <param name="limit">number of rows to return (must be &gt;= 0)</param>
    /// <param name="offset">number of rows to skip (must be &gt;= 0)</param>
    /// <param name="cancellationToken">token used to cancel the operation</param>
    /// <returns>paged result containing page items and total row count; on databases with multiple connections, items of a result with rows hold their connection until read to the end, or until an enumerator which has started reading them is disposed</returns>
    public Task<WindowResult<T, long>> ExecutePagedAsync(int limit, int offset, CancellationToken cancellationToken = default) {
        return ExecutePagedAsync(null, limit, offset, cancellationToken);
    }

    /// <summary>
    /// executes the operation as a single-statement paged load, returning both the page items and the total matching count
    /// without a second SQL round trip. Sugar over <see cref="ExecuteWindowedAsync{TWindow}"/> using <c>DB.CountOver()</c>.
    /// </summary>
    /// <param name="transaction">transaction to use (optional)</param>
    /// <param name="limit">number of rows to return (must be &gt;= 0)</param>
    /// <param name="offset">number of rows to skip (must be &gt;= 0)</param>
    /// <param name="cancellationToken">token used to cancel the operation</param>
    /// <returns>paged result containing page items and total row count; on databases with multiple connections, items of a result with rows hold their connection until read to the end, or until an enumerator which has started reading them is disposed</returns>
    public Task<WindowResult<T, long>> ExecutePagedAsync(Transaction transaction, int limit, int offset, CancellationToken cancellationToken = default) {
        if (limit < 0) throw new ArgumentOutOfRangeException(nameof(limit), "limit must be >= 0");
        if (offset < 0) throw new ArgumentOutOfRangeException(nameof(offset), "offset must be >= 0");
        Limit(limit);
        Offset(offset);
        return Prepare(false).ExecuteWindowedAsync<long>(transaction, DB.CountOver(), cancellationToken);
    }

    /// <summary>Creates a named reference to this load.</summary>
    /// <param name="name">Unqualified statement-local name.</param>
    /// <returns>Named expression definition and reference.</returns>
    public CommonTableExpression AsCte(string name) => new(name, this, dbclient.DBInfo);

    /// <summary>Appends ordered common table expressions.</summary>
    /// <param name="definitions">Definitions in dependency order.</param>
    /// <returns>This load operation.</returns>
    public LoadOperation<T> With(params CommonTableExpression[] definitions) {
        CommonTableExpression.AddDefinitions(expressions, definitions);
        return this;
    }

    /// <summary>
    /// specifies an operation (subselect) to load data from
    /// </summary>
    /// <param name="operation">operation to load data from</param>
    /// <returns>this operation for fluent operations</returns>
    public LoadOperation<T> From(IDatabaseOperation operation) {
        from = operation;
        return this;
    }

    /// <summary>
    /// specifies fields to be loaded
    /// </summary>
    /// <param name="fields">fields to be specified</param>
    /// <returns>this operation for fluent behavior</returns>
    public LoadOperation<T> Fields(params IDBField[] fields) {
        columns.AddRange(fields);
        return this;
    }

    /// <summary>
    /// specifies fields to be loaded
    /// </summary>
    /// <param name="fields">fields to be specified</param>
    /// <returns>this operation for fluent behavior</returns>
    public LoadOperation<T> Fields(params Expression<Func<T, object>>[] fields) {
        columns.AddRange(fields.Select(EntityField.Create));
        return this;
    }

    /// <summary>
    /// specifies fields to be loaded
    /// </summary>
    /// <param name="fields">fields to be specified</param>
    /// <returns>this operation for fluent behavior</returns>
    public LoadOperation<T> Fields<TEntity>(params Expression<Func<TEntity, object>>[] fields) {
        columns.AddRange(fields.Select(EntityField.Create));
        return this;
    }

    /// <summary>
    /// specifies fields to be loaded
    /// </summary>
    /// <param name="entityAlias">alias of table to load fields from</param>
    /// <param name="fields">fields to be specified</param>
    /// <returns>this operation for fluent behavior</returns>
    public LoadOperation<T> Fields<TEntity>(string entityAlias, params Expression<Func<TEntity, object>>[] fields) {
        columns.AddRange(fields.Select(f => DB.Property(f, entityAlias)));
        return this;
    }

    /// <summary>
    /// provides an alias to use for the operation
    /// </summary>
    /// <remarks>
    /// necessary to prevent conflicts if the loaded type is used multiple times in a complex query
    /// </remarks>
    /// <param name="tablealias">name of alias to use</param>
    /// <returns>this operation for fluent behavior</returns>
    public LoadOperation<T> Alias(string tablealias) {
        alias = tablealias;
        return this;
    }

    /// <summary>
    /// executes a union with another statement
    /// </summary>
    /// <param name="operation">operation to use as union</param>
    /// <returns>this operation for fluent behavior</returns>
    public LoadOperation<T> Union(IDatabaseOperation operation) {
        unions.Add(operation);
        return this;
    }

    /// <summary>
    /// specifies to only load rows with distinct values
    /// </summary>
    /// <returns></returns>
    public LoadOperation<T> Distinct() {
        distinct = true;
        return this;
    }

    /// <summary>
    /// adds criterias for the operation, combined with earlier ones by AND
    /// </summary>
    /// <param name="criterias"></param>
    /// <returns></returns>
    public LoadOperation<T> Where(Expression<Func<T, bool>> criterias) {
        Criterias = ConjunctionExpression.Combine(Criterias, criterias);
        return this;
    }

    /// <summary>
    /// adds having criterias for the operation, combined with earlier ones by AND
    /// </summary>
    /// <param name="criterias"></param>
    /// <returns></returns>
    public LoadOperation<T> Having(Expression<Func<T, bool>> criterias) {
        Havings = ConjunctionExpression.Combine(Havings, criterias);
        return this;
    }

    /// <summary>
    /// specifies an order
    /// </summary>
    /// <param name="fields"></param>
    /// <returns></returns>
    public LoadOperation<T> OrderBy(params OrderByCriteria[] fields) {
        if(fields.Length == 0)
            throw new InvalidOperationException("at least one criteria has to be specified");

        orderbycriterias = fields;
        return this;
    }

    /// <summary>
    /// specifies sort criterias
    /// </summary>
    /// <param name="fields">fields to order the result set by</param>
    /// <returns>this operation for fluent behavior</returns>
    public LoadOperation<T> OrderBy(params Expression<Func<T, object>>[] fields) {
        OrderByCriteria[] criteriafields = fields.Select(f => new OrderByCriteria(Field.Property(f))).ToArray();
        return OrderBy(criteriafields);
    }

    /// <summary>
    /// specifies sort criterias
    /// </summary>
    /// <param name="fields">fields to order the result set by</param>
    /// <returns>this operation for fluent behavior</returns>
    public LoadOperation<T> OrderByDesc(params Expression<Func<T, object>>[] fields) {
        OrderByCriteria[] criteriafields = fields.Select(f => new OrderByCriteria(Field.Property(f), false)).ToArray();
        return OrderBy(criteriafields);
    }

    /// <summary>
    /// groups the results by the specified fields
    /// </summary>
    /// <param name="fields"></param>
    /// <returns></returns>
    public LoadOperation<T> GroupBy(params IDBField[] fields) {
        if(fields.Length == 0)
            throw new InvalidOperationException("at least one group criteria has to be specified");

        groupbycriterias.AddRange(fields);
        return this;
    }

    /// <summary>
    /// groups the results by the specified fields
    /// </summary>
    /// <param name="fields">fields by which to group operation</param>
    /// <returns>operation for fluid behavior</returns>
    public LoadOperation<T> GroupBy(params Expression<Func<T, object>>[] fields) {
        return GroupBy(fields.Select(Field.Property).Cast<IDBField>().ToArray());
    }

    /// <summary>
    /// specifies a limited number of rows to return
    /// </summary>
    /// <param name="limit">number of rows to return</param>
    public LoadOperation<T> Limit(long limit) {
        LimitStatement ??= new();
        LimitStatement.Limit = DB.Constant(limit);
        return this;
    }

    /// <summary>
    /// specifies a limited number of rows to return
    /// </summary>
    /// <param name="limit">number of rows to return</param>
    public LoadOperation<T> Limit(ISqlToken limit) {
        LimitStatement ??= new();
        LimitStatement.Limit = limit;
        return this;
    }

    /// <summary>
    /// specifies an offset from which on to return result rows
    /// </summary>
    /// <param name="offset">number of rows to skip</param>
    public LoadOperation<T> Offset(long offset) {
        LimitStatement ??= new();
        LimitStatement.Offset = new ConstantValue(offset);
        return this;
    }

    /// <summary>
    /// specifies an offset from which on to return result rows
    /// </summary>
    /// <param name="offset">number of rows to skip</param>
    public LoadOperation<T> Offset(ISqlToken offset) {
        LimitStatement ??= new();
        LimitStatement.Offset = offset;
        return this;
    }

    /// <summary>
    /// joins another type to the operation
    /// </summary>
    /// <typeparam name="TJoin">type to join</typeparam>
    /// <param name="criteria">join criteria</param>
    /// <param name="joinAlias">alias to use</param>
    /// <returns>this load operation for fluent behavior</returns>
    public LoadOperation<T, TJoin> Join<TJoin>(Expression<Func<T, TJoin, bool>> criteria, string joinAlias = null) {
        joinoperations.Add(new(typeof(TJoin), criteria, JoinOp.Inner, null, joinAlias));
        return new(this);
    }

    /// <summary>
    /// joins another type to the operation
    /// </summary>
    /// <param name="operation">operation to join</param>
    /// <param name="criteria">join criteria</param>
    /// <param name="joinAlias">alias to use</param>
    /// <returns>this load operation for fluent behavior</returns>
    public LoadOperation<T> Join(IDatabaseOperation operation, Expression<Func<T, bool>> criteria, string joinAlias = null) {
        joinoperations.Add(new(operation, criteria, JoinOp.Inner, null, joinAlias));
        return new(this);
    }

    /// <summary>
    /// joins another type to the operation
    /// </summary>
    /// <typeparam name="TJoin">type to join</typeparam>
    /// <param name="criteria">join criteria</param>
    /// <param name="joinAlias">alias to use</param>
    /// <returns>this load operation for fluent behavior</returns>
    public LoadOperation<T, TJoin> LeftJoin<TJoin>(Expression<Func<T, TJoin, bool>> criteria, string joinAlias = null) {
        joinoperations.Add(new(typeof(TJoin), criteria, JoinOp.Left, null, joinAlias));
        return new(this);
    }

    /// <summary>
    /// joins another type to the operation
    /// </summary>
    /// <param name="operation">operation to join</param>
    /// <param name="criteria">join criteria</param>
    /// <param name="joinAlias">alias to use</param>
    /// <returns>this load operation for fluent behavior</returns>
    public LoadOperation<T> LeftJoin(IDatabaseOperation operation, Expression<Func<T, bool>> criteria, string joinAlias = null) {
        joinoperations.Add(new(operation, criteria, JoinOp.Left, null, joinAlias));
        return new(this);
    }

    /// <summary>
    /// generates a unique lateral-join alias of the form <c>lat{N}</c>, scanning existing join
    /// aliases for collisions and incrementing until the candidate is clean.
    /// </summary>
    string GenerateLateralAlias() {
        int n = 0;
        string candidate;
        do {
            candidate = $"lat{n++}";
        } while (joinoperations.Any(j => j.Alias == candidate));
        return candidate;
    }

    /// <summary>
    /// adds a cross lateral join (inner-equivalent correlated subquery join) to the operation.
    /// The inner subquery is evaluated once per outer row; rows with no matching inner result are dropped.
    /// <para>
    /// Postgres / MySQL: emits <c>INNER JOIN LATERAL (...) AS alias ON TRUE</c> (or <c>ON criteria</c> if provided).
    /// MSSQL: emits <c>CROSS APPLY (...) AS alias</c>.
    /// SQLite: throws <see cref="NotSupportedException"/> at <c>Prepare()</c> time.
    /// Check <c>IDBInfo.SupportsLateralJoin</c> to branch before calling this method on SQLite-backed clients.
    /// </para>
    /// </summary>
    /// <param name="inner">the inner (lateral) operation, typically a <see cref="LoadOperation{TInner}"/></param>
    /// <param name="criteria">optional ON-clause criteria; when <c>null</c> the renderer emits <c>ON TRUE</c></param>
    /// <param name="joinAlias">alias for the lateral result; when <c>null</c> a unique <c>lat{N}</c> alias is generated</param>
    /// <returns>this operation for fluent chaining</returns>
    public LoadOperation<T> LateralJoin(IDatabaseOperation inner, Expression<Func<T, bool>> criteria = null, string joinAlias = null) {
        if (inner is null) throw new ArgumentNullException(nameof(inner));
        joinoperations.Add(new(inner, criteria, JoinOp.CrossLateral, null, joinAlias ?? GenerateLateralAlias()));
        return new(this);
    }

    /// <summary>
    /// adds a cross lateral join that exposes the inner type as a typed parameter to subsequent
    /// <c>Where(Func&lt;T, TInner, bool&gt;)</c> and other two-typed-parameter fluent calls.
    /// </summary>
    /// <typeparam name="TInner">the entity type produced by the lateral subquery</typeparam>
    /// <param name="inner">the inner (lateral) operation</param>
    /// <param name="criteria">optional ON-clause criteria</param>
    /// <param name="joinAlias">alias for the lateral result; auto-generated when <c>null</c></param>
    /// <returns>two-typed-parameter load operation for fluent chaining</returns>
    public LoadOperation<T, TInner> LateralJoin<TInner>(IDatabaseOperation inner, Expression<Func<T, TInner, bool>> criteria = null, string joinAlias = null) {
        if (inner is null) throw new ArgumentNullException(nameof(inner));
        joinoperations.Add(new(inner, criteria, JoinOp.CrossLateral, null, joinAlias ?? GenerateLateralAlias()));
        return new(this);
    }

    /// <summary>
    /// adds a left lateral join (outer-equivalent correlated subquery join) to the operation.
    /// Outer rows are preserved with <c>NULL</c> in inner columns when the lateral yields no rows.
    /// <para>
    /// Postgres / MySQL: emits <c>LEFT JOIN LATERAL (...) AS alias ON TRUE</c> (or <c>ON criteria</c> if provided).
    /// MSSQL: emits <c>OUTER APPLY (...) AS alias</c>.
    /// SQLite: throws <see cref="NotSupportedException"/> at <c>Prepare()</c> time.
    /// Check <c>IDBInfo.SupportsLateralJoin</c> to branch before calling this method on SQLite-backed clients.
    /// </para>
    /// </summary>
    /// <param name="inner">the inner (lateral) operation</param>
    /// <param name="criteria">optional ON-clause criteria; when <c>null</c> the renderer emits <c>ON TRUE</c></param>
    /// <param name="joinAlias">alias for the lateral result; when <c>null</c> a unique <c>lat{N}</c> alias is generated</param>
    /// <returns>this operation for fluent chaining</returns>
    public LoadOperation<T> LeftLateralJoin(IDatabaseOperation inner, Expression<Func<T, bool>> criteria = null, string joinAlias = null) {
        if (inner is null) throw new ArgumentNullException(nameof(inner));
        joinoperations.Add(new(inner, criteria, JoinOp.LeftLateral, null, joinAlias ?? GenerateLateralAlias()));
        return new(this);
    }

    /// <summary>
    /// adds a left lateral join that exposes the inner type as a typed parameter to subsequent
    /// two-typed-parameter fluent calls.
    /// </summary>
    /// <typeparam name="TInner">the entity type produced by the lateral subquery</typeparam>
    /// <param name="inner">the inner (lateral) operation</param>
    /// <param name="criteria">optional ON-clause criteria</param>
    /// <param name="joinAlias">alias for the lateral result; auto-generated when <c>null</c></param>
    /// <returns>two-typed-parameter load operation for fluent chaining</returns>
    public LoadOperation<T, TInner> LeftLateralJoin<TInner>(IDatabaseOperation inner, Expression<Func<T, TInner, bool>> criteria = null, string joinAlias = null) {
        if (inner is null) throw new ArgumentNullException(nameof(inner));
        joinoperations.Add(new(inner, criteria, JoinOp.LeftLateral, null, joinAlias ?? GenerateLateralAlias()));
        return new(this);
    }

    /// <inheritdoc />
    void IDatabaseOperation.Prepare(IOperationPreparator preparator) {
        CommonTableExpression.PrepareDefinitions(expressions, preparator);
        if (columns.Count == 0)
            columns.AddRange(typeof(T).GetProperties().Select(p => Field.Property<T>(p.Name)));

        List<string> aliases = [];
        string tablealias = null;

        if (!string.IsNullOrEmpty(alias)) {
            tablealias = alias;
            aliases.Add(tablealias);
        }
        else if(joinoperations.Count > 0) {
            tablealias = "t";
            aliases.Add(tablealias);
        }

        if(!string.IsNullOrEmpty(tablealias))
            IdentifierGuard.Simple(tablealias, "alias");

        preparator.AppendText("SELECT");
            
        if(distinct)
            preparator.AppendText("DISTINCT");

        EntityDescriptor descriptor = typeof(T) == typeof(object) ? null : descriptorgetter(typeof(T));

        bool flag = true;
        foreach(IDBField criteria in columns) {
            if (flag)
                flag = false;
            else preparator.AppendText(",");
            preparator.AppendField(criteria, dbclient.DBInfo, descriptorgetter, tablealias);
        }

        if (from != null) {
            preparator.AppendText("FROM (");
            from.Prepare(preparator);
            preparator.AppendText(")");
        }
        else if(descriptor != null)
            preparator.AppendText("FROM").AppendText(descriptor.TableName);

        if(!string.IsNullOrEmpty(tablealias))
            preparator.AppendText("AS").AppendText(tablealias);
            
        if(joinoperations.Count > 0) {
            foreach(JoinOperation operation in joinoperations) {
                dbclient.DBInfo.AppendJoin(operation, preparator, descriptorgetter, tablealias);
                aliases.Add(operation.Alias);
            }
        }

        if(Criterias != null) {
            preparator.AppendText("WHERE");
            CriteriaVisitor.GetCriteriaText(Criterias, descriptorgetter, dbclient.DBInfo, preparator, aliases.ToArray());
        }

        flag = true;
        if(groupbycriterias.Count>0) {
            preparator.AppendText("GROUP BY");

            foreach(IDBField criteria in groupbycriterias) {
                if(flag)
                    flag = false;
                else
                    preparator.AppendText(",");
                preparator.AppendField(criteria, dbclient.DBInfo, descriptorgetter, tablealias);
            }
        }

        flag = true;
        if(orderbycriterias != null) {
            preparator.AppendText("ORDER BY");

            foreach(OrderByCriteria criteria in orderbycriterias) {
                if(flag)
                    flag = false;
                else
                    preparator.AppendText(",");
                preparator.AppendField(criteria.Field, dbclient.DBInfo, descriptorgetter, tablealias);

                if(!criteria.Ascending)
                    preparator.AppendText("DESC");
            }
        }

        if(Havings != null) {
            preparator.AppendText("HAVING");
            CriteriaVisitor.GetCriteriaText(Havings, descriptorgetter, dbclient.DBInfo, preparator, aliases.ToArray());
        }

        if(!ReferenceEquals(LimitStatement, null))
            preparator.AppendField(LimitStatement, dbclient.DBInfo, descriptorgetter, tablealias);

        foreach(IDatabaseOperation union in unions) {
            preparator.AppendText("UNION ALL");
            union.Prepare(preparator);
        }
    }
}

/// <summary>
/// operation used to load values of an entity
/// </summary>
public class LoadOperation : ILoadOperation {
    readonly IDBClient dbclient;
    readonly Func<Type, EntityDescriptor> descriptorgetter;
    readonly List<IDBField> columns = [];
    OrderByCriteria[] orderbycriterias;
    IDatabaseOperation from;
    readonly List<IDBField> groupbycriterias = [];
    readonly List<JoinOperation> joinoperations = [];
    bool distinct;
    string alias;
    readonly List<CommonTableExpression> expressions = [];
    readonly List<IDatabaseOperation> unions = [];

    /// <summary>
    /// creates a new <see cref="LoadOperation{T}"/>
    /// </summary>
    /// <param name="origin">operation of which to copy existing specifications</param>
    internal LoadOperation(LoadOperation origin)
        : this(origin.dbclient, origin.descriptorgetter, origin.columns) {
        orderbycriterias = origin.orderbycriterias;
        groupbycriterias = origin.groupbycriterias;
        joinoperations = origin.joinoperations;
        LimitStatement = origin.LimitStatement;
        Criterias = origin.Criterias;
        Havings = origin.Havings;
        distinct = origin.distinct;
        alias = origin.alias;
        expressions.AddRange(origin.expressions);
        unions.AddRange(origin.unions);
        from = origin.from;
    }

    /// <summary>
    /// creates a new <see cref="LoadOperation{T}"/>
    /// </summary>
    /// <param name="dbclient"> </param>
    /// <param name="fields">fields to load</param>
    /// <param name="descriptorgetter"></param>
    public LoadOperation(IDBClient dbclient, Func<Type, EntityDescriptor> descriptorgetter, params Expression<Func<object>>[] fields) {
        this.descriptorgetter = descriptorgetter;
        this.dbclient = dbclient;
        columns.AddRange(fields.Select(EntityField.Create));
    }

    /// <summary>
    /// creates a new <see cref="LoadOperation{T}"/>
    /// </summary>
    /// <param name="dbclient">client used for database access</param>
    /// <param name="fields">fields to load</param>
    /// <param name="descriptorgetter">func used to retrieve entity models</param>
    public LoadOperation(IDBClient dbclient, Func<Type, EntityDescriptor> descriptorgetter, params IDBField[] fields) {
        this.descriptorgetter = descriptorgetter;
        this.dbclient = dbclient;
        columns.AddRange(fields);
    }

    /// <summary>
    /// creates a new <see cref="LoadOperation{T}"/>
    /// </summary>
    /// <param name="dbclient">client used for database access</param>
    /// <param name="fields">fields to load</param>
    /// <param name="descriptorgetter">func used to retrieve entity models</param>
    public LoadOperation(IDBClient dbclient, Func<Type, EntityDescriptor> descriptorgetter, IEnumerable<IDBField> fields) {
        this.descriptorgetter = descriptorgetter;
        this.dbclient = dbclient;
        columns.AddRange(fields);
    }

    /// <summary>
    /// limit to use when loading
    /// </summary>
    protected LimitField LimitStatement { get; set; }

    /// <summary>
    /// operations to join
    /// </summary>
    protected internal List<JoinOperation> JoinOperations => joinoperations;

    /// <summary>
    /// criterias to use when loading
    /// </summary>
    protected Expression Criterias { get; set; }

    /// <summary>
    /// having criterias
    /// </summary>
    protected Expression Havings { get; set; }

    /// <inheritdoc />
    public CommonTableExpression AsCte(string name) => new(name, this, dbclient.DBInfo);

    /// <summary>Appends ordered common table expressions.</summary>
    /// <param name="definitions">Definitions in dependency order.</param>
    /// <returns>This load operation.</returns>
    public LoadOperation With(params CommonTableExpression[] definitions) {
        CommonTableExpression.AddDefinitions(expressions, definitions);
        return this;
    }

    /// <inheritdoc />
    ILoadOperation ILoadOperation.With(params CommonTableExpression[] definitions) => With(definitions);

    /// <summary>
    /// specifies an operation (subselect) to load data from
    /// </summary>
    /// <param name="operation">operation to load data from</param>
    /// <returns>this operation for fluent operations</returns>
    public LoadOperation From(IDatabaseOperation operation) {
        from = operation;
        return this;
    }

    /// <inheritdoc />
    public Clients.Tables.DataTable Execute(params object[] parameters) {
        return Prepare(false).Execute(parameters);
    }

    /// <inheritdoc />
    public Clients.Tables.DataTable Execute(Transaction transaction, params object[] parameters) {
        return Prepare(false).Execute(transaction, parameters);
    }

    /// <inheritdoc />
    public Task<Clients.Tables.DataTable> ExecuteAsync(params object[] parameters) {
        return Prepare(false).ExecuteAsync(parameters);
    }

    /// <inheritdoc />
    public Task<Clients.Tables.DataTable> ExecuteAsync(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteAsync(transaction, parameters);
    }

    /// <inheritdoc />
    public TScalar ExecuteScalar<TScalar>(params object[] parameters) {
        return Prepare(false).ExecuteScalar<TScalar>(parameters);
    }

    /// <inheritdoc />
    public TScalar ExecuteScalar<TScalar>(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteScalar<TScalar>(transaction, parameters);
    }

    /// <inheritdoc />
    public Task<TScalar> ExecuteScalarAsync<TScalar>(params object[] parameters) {
        return Prepare(false).ExecuteScalarAsync<TScalar>(parameters);
    }

    /// <inheritdoc />
    public Task<TScalar> ExecuteScalarAsync<TScalar>(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteScalarAsync<TScalar>(transaction, parameters);
    }

    /// <inheritdoc />
    public IEnumerable<TScalar> ExecuteSet<TScalar>(params object[] parameters) {
        return Prepare(false).ExecuteSet<TScalar>(parameters);
    }

    /// <inheritdoc />
    public IEnumerable<TScalar> ExecuteSet<TScalar>(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteSet<TScalar>(transaction, parameters);
    }

    /// <inheritdoc />
    public IAsyncEnumerable<TScalar> ExecuteSetAsync<TScalar>(params object[] parameters) {
        return Prepare(false).ExecuteSetAsync<TScalar>(parameters);
    }

    /// <inheritdoc />
    public IAsyncEnumerable<TScalar> ExecuteSetAsync<TScalar>(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteSetAsync<TScalar>(transaction, parameters);
    }

    /// <inheritdoc />
    public IEnumerable<TType> ExecuteTypes<TType>(Func<Row, TType> assignments, params object[] parameters) {
        return Prepare(false).ExecuteTypes(assignments, parameters);
    }

    /// <inheritdoc />
    public IEnumerable<TType> ExecuteTypes<TType>(Func<Row, TType> assignments, Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteTypes(transaction, assignments, parameters);
    }

    /// <inheritdoc />
    public Task<TType> ExecuteTypeAsync<TType>(Func<Row, TType> assignments, params object[] parameters) {
        return Prepare(false).ExecuteTypeAsync(assignments, parameters);
    }

    /// <inheritdoc />
    public Task<TType> ExecuteTypeAsync<TType>(Func<Row, TType> assignments, Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteTypeAsync(transaction, assignments, parameters);
    }

    /// <inheritdoc />
    public IAsyncEnumerable<TType> ExecuteTypesAsync<TType>(Func<Row, TType> assignments, params object[] parameters) {
        return Prepare(false).ExecuteTypesAsync(assignments, parameters);
    }

    /// <inheritdoc />
    public IAsyncEnumerable<TType> ExecuteTypesAsync<TType>(Func<Row, TType> assignments, Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteTypesAsync(transaction, assignments, parameters);
    }

    /// <inheritdoc />
    public IEnumerable<TEntity> ExecuteEntities<TEntity>(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteEntities<TEntity>(transaction, parameters);
    }

    /// <inheritdoc />
    public TEntity ExecuteEntity<TEntity>(Transaction transaction, params object[] parameters) {
        if (LimitStatement?.Limit == null)
            Limit(1);
        return Prepare(false).ExecuteEntity<TEntity>(transaction, parameters);
    }

    /// <inheritdoc />
    public Task<TEntity> ExecuteEntityAsync<TEntity>(Transaction transaction, params object[] parameters) {
        if (LimitStatement?.Limit == null)
            Limit(1);
        return Prepare(false).ExecuteEntityAsync<TEntity>(transaction, parameters);
    }

    /// <inheritdoc />
    public IAsyncEnumerable<TEntity> ExecuteEntitiesAsync<TEntity>(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteEntitiesAsync<TEntity>(transaction, parameters);
    }

    /// <inheritdoc />
    public IAsyncEnumerable<TEntity> ExecuteEntitiesAsync<TEntity>(params object[] parameters) {
        return ExecuteEntitiesAsync<TEntity>(null, parameters);
    }

    /// <inheritdoc />
    public IEnumerable<TEntity> ExecuteEntities<TEntity>(params object[] parameters) {
        return ExecuteEntities<TEntity>(null, parameters);
    }

    /// <inheritdoc />
    public Task<TEntity> ExecuteEntityAsync<TEntity>(params object[] parameters) {
        return ExecuteEntityAsync<TEntity>(null, parameters);
    }

    /// <inheritdoc />
    public TEntity ExecuteEntity<TEntity>(params object[] parameters) {
        return ExecuteEntity<TEntity>(null, parameters);
    }

    /// <inheritdoc />
    public IDataReader ExecuteReader(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteReader(transaction, parameters);
    }

    /// <inheritdoc />
    public IDataReader ExecuteReader(params object[] parameters) {
        return ExecuteReader(null, parameters);
    }

    /// <inheritdoc />
    public Task<Reader> ExecuteReaderAsync(Transaction transaction, params object[] parameters) {
        return Prepare(false).ExecuteReaderAsync(transaction, parameters);
    }

    /// <inheritdoc />
    public Task<Reader> ExecuteReaderAsync(params object[] parameters) {
        return ExecuteReaderAsync(null, parameters);
    }

    PreparedLoadOperation Prepare(bool dbPrepare) {
        OperationPreparator preparator = new();
        ((IDatabaseOperation)this).Prepare(preparator);
        return preparator.GetLoadValuesOperation(dbclient, descriptorgetter, dbPrepare);
    }

    /// <inheritdoc />
    public PreparedLoadOperation Prepare() {
        return Prepare(true);
    }

    /// <inheritdoc />
    public ILoadOperation Fields(params IDBField[] fields) {
        columns.AddRange(fields);
        return this;
    }

    /// <inheritdoc />
    public ILoadOperation Fields(params Expression<Func<object>>[] fields) {
        columns.AddRange(fields.Select(EntityField.Create));
        return this;
    }

    /// <inheritdoc />
    public ILoadOperation Fields<TEntity>(params Expression<Func<TEntity, object>>[] fields) {
        columns.AddRange(fields.Select(EntityField.Create));
        return this;
    }

    /// <inheritdoc />
    public ILoadOperation Fields<TEntity>(string entityAlias, params Expression<Func<TEntity, object>>[] fields) {
        columns.AddRange(fields.Select(f => DB.Property(f, entityAlias)));
        return this;
    }

    /// <inheritdoc />
    public ILoadOperation Alias(string tablealias) {
        alias = tablealias;
        return this;
    }

    /// <inheritdoc />
    public ILoadOperation Union(IDatabaseOperation operation) {
        unions.Add(operation);
        return this;
    }

    /// <inheritdoc />
    public ILoadOperation Distinct() {
        distinct = true;
        return this;
    }

    /// <inheritdoc />
    public ILoadOperation Where(Expression<Func<bool>> criterias) {
        Criterias = ConjunctionExpression.Combine(Criterias, criterias);
        return this;
    }

    /// <inheritdoc />
    public ILoadOperation Having(Expression<Func<bool>> criterias) {
        Havings = ConjunctionExpression.Combine(Havings, criterias);
        return this;
    }

    /// <inheritdoc />
    public ILoadOperation OrderBy(params OrderByCriteria[] fields) {
        if (fields.Length == 0)
            throw new InvalidOperationException("at least one criteria has to be specified");

        orderbycriterias = fields;
        return this;
    }

    /// <inheritdoc />
    public ILoadOperation OrderBy(params Expression<Func<object>>[] fields) {
        OrderByCriteria[] criteriafields = fields.Select(f => new OrderByCriteria(EntityField.Create(f))).ToArray();
        return OrderBy(criteriafields);
    }

    /// <inheritdoc />
    public ILoadOperation OrderByDesc(params Expression<Func<object>>[] fields) {
        OrderByCriteria[] criteriafields = fields.Select(f => new OrderByCriteria(EntityField.Create(f), false)).ToArray();
        return OrderBy(criteriafields);
    }

    /// <inheritdoc />
    public ILoadOperation GroupBy(params IDBField[] fields) {
        if (fields.Length == 0)
            throw new InvalidOperationException("at least one group criteria has to be specified");

        groupbycriterias.AddRange(fields);
        return this;
    }

    /// <inheritdoc />
    public ILoadOperation GroupBy(params Expression<Func<object>>[] fields) {
        return GroupBy(fields.Select(EntityField.Create).Cast<IDBField>().ToArray());
    }

    /// <inheritdoc />
    public ILoadOperation Limit(long limit) {
        LimitStatement ??= new();
        LimitStatement.Limit = DB.Constant(limit);
        return this;
    }

    /// <inheritdoc />
    public ILoadOperation Limit(ISqlToken limit) {
        LimitStatement ??= new();
        LimitStatement.Limit = limit;
        return this;
    }

    /// <inheritdoc />
    public ILoadOperation Offset(long offset) {
        LimitStatement ??= new();
        LimitStatement.Offset = new ConstantValue(offset);
        return this;
    }

    /// <inheritdoc />
    public ILoadOperation Offset(ISqlToken offset) {
        LimitStatement ??= new();
        LimitStatement.Offset = offset;
        return this;
    }

    /// <inheritdoc />
    public ILoadOperation Join<TJoin>(Expression<Func<TJoin, bool>> criteria, string joinAlias = null) {
        joinoperations.Add(new(typeof(TJoin), criteria, JoinOp.Inner, null, joinAlias));
        return new LoadOperation(this);
    }

    /// <inheritdoc />
    public ILoadOperation Join(IDatabaseOperation operation, Expression<Func<bool>> criteria, string joinAlias = null) {
        joinoperations.Add(new(operation, criteria, JoinOp.Inner, null, joinAlias));
        return new LoadOperation(this);
    }

    /// <inheritdoc />
    public ILoadOperation LeftJoin<TJoin>(Expression<Func<TJoin, bool>> criteria, string joinAlias = null) {
        joinoperations.Add(new(typeof(TJoin), criteria, JoinOp.Left, null, joinAlias));
        return new LoadOperation(this);
    }

    /// <inheritdoc />
    public ILoadOperation LeftJoin(IDatabaseOperation operation, Expression<Func<bool>> criteria, string joinAlias = null) {
        joinoperations.Add(new(operation, criteria, JoinOp.Left, null, joinAlias));
        return new LoadOperation(this);
    }

    /// <summary>
    /// generates a unique lateral-join alias of the form <c>lat{N}</c>, scanning existing join
    /// aliases for collisions and incrementing until the candidate is clean.
    /// </summary>
    string GenerateLateralAlias() {
        int n = 0;
        string candidate;
        do {
            candidate = $"lat{n++}";
        } while (joinoperations.Any(j => j.Alias == candidate));
        return candidate;
    }

    /// <summary>
    /// adds a cross lateral join (inner-equivalent correlated subquery join) to the operation.
    /// See <see cref="LoadOperation{T}.LateralJoin"/> for the full dialect behavior matrix.
    /// </summary>
    /// <param name="inner">the inner (lateral) operation</param>
    /// <param name="criteria">optional ON-clause criteria; when <c>null</c> the renderer emits <c>ON TRUE</c></param>
    /// <param name="joinAlias">alias for the lateral result; auto-generated when <c>null</c></param>
    /// <returns>this operation for fluent chaining</returns>
    public LoadOperation LateralJoin(IDatabaseOperation inner, Expression<Func<bool>> criteria = null, string joinAlias = null) {
        if (inner is null) throw new ArgumentNullException(nameof(inner));
        joinoperations.Add(new(inner, criteria, JoinOp.CrossLateral, null, joinAlias ?? GenerateLateralAlias()));
        return new LoadOperation(this);
    }

    /// <summary>
    /// adds a left lateral join (outer-equivalent correlated subquery join) to the operation.
    /// See <see cref="LoadOperation{T}.LeftLateralJoin"/> for the full dialect behavior matrix.
    /// </summary>
    /// <param name="inner">the inner (lateral) operation</param>
    /// <param name="criteria">optional ON-clause criteria; when <c>null</c> the renderer emits <c>ON TRUE</c></param>
    /// <param name="joinAlias">alias for the lateral result; auto-generated when <c>null</c></param>
    /// <returns>this operation for fluent chaining</returns>
    public LoadOperation LeftLateralJoin(IDatabaseOperation inner, Expression<Func<bool>> criteria = null, string joinAlias = null) {
        if (inner is null) throw new ArgumentNullException(nameof(inner));
        joinoperations.Add(new(inner, criteria, JoinOp.LeftLateral, null, joinAlias ?? GenerateLateralAlias()));
        return new LoadOperation(this);
    }

    /// <inheritdoc />
    void IDatabaseOperation.Prepare(IOperationPreparator preparator) {
        CommonTableExpression.PrepareDefinitions(expressions, preparator);
        if (columns.Count == 0)
            throw new InvalidOperationException("You need to specify fields to load");

        List<string> aliases = [];
        string tablealias = null;

        if (!string.IsNullOrEmpty(alias)) {
            tablealias = alias;
            aliases.Add(tablealias);
        }
        else if (joinoperations.Count > 0) {
            tablealias = "t";
            aliases.Add(tablealias);
        }

        if(!string.IsNullOrEmpty(tablealias))
            IdentifierGuard.Simple(tablealias, "alias");

        preparator.AppendText("SELECT");

        if (distinct)
            preparator.AppendText("DISTINCT");

        bool flag = true;
        foreach (IDBField criteria in columns) {
            if (flag)
                flag = false;
            else preparator.AppendText(",");
            preparator.AppendField(criteria, dbclient.DBInfo, descriptorgetter, tablealias);
        }

        if (from != null) {
            preparator.AppendText("FROM (");
            from.Prepare(preparator);
            preparator.AppendText(")");
        }
        
        if (!string.IsNullOrEmpty(tablealias))
            preparator.AppendText("AS").AppendText(tablealias);

        if (joinoperations.Count > 0) {
            foreach (JoinOperation operation in joinoperations) {
                dbclient.DBInfo.AppendJoin(operation, preparator, descriptorgetter, tablealias);
                aliases.Add(operation.Alias);
            }
        }

        if (Criterias != null) {
            preparator.AppendText("WHERE");
            CriteriaVisitor.GetCriteriaText(Criterias, descriptorgetter, dbclient.DBInfo, preparator, aliases.ToArray());
        }

        flag = true;
        if (groupbycriterias.Count > 0) {
            preparator.AppendText("GROUP BY");

            foreach (IDBField criteria in groupbycriterias) {
                if (flag)
                    flag = false;
                else
                    preparator.AppendText(",");
                preparator.AppendField(criteria, dbclient.DBInfo, descriptorgetter, tablealias);
            }
        }

        flag = true;
        if (orderbycriterias != null) {
            preparator.AppendText("ORDER BY");

            foreach (OrderByCriteria criteria in orderbycriterias) {
                if (flag)
                    flag = false;
                else
                    preparator.AppendText(",");
                preparator.AppendField(criteria.Field, dbclient.DBInfo, descriptorgetter, tablealias);

                if (!criteria.Ascending)
                    preparator.AppendText("DESC");
            }
        }

        if (Havings != null) {
            preparator.AppendText("HAVING");
            CriteriaVisitor.GetCriteriaText(Havings, descriptorgetter, dbclient.DBInfo, preparator, aliases.ToArray());
        }

        if (!ReferenceEquals(LimitStatement, null))
            preparator.AppendField(LimitStatement, dbclient.DBInfo, descriptorgetter, tablealias);

        foreach (IDatabaseOperation union in unions) {
            preparator.AppendText("UNION ALL");
            union.Prepare(preparator);
        }
    }
}
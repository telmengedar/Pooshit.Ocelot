# P00Sh:7 Ocelot Database Manager

Simple nonintrusive entitymanager to access a database without the need to include sql strings into your project.

## Compatibility

This library can interact with **Sqlite**, **PostgreSQL**, **MySQL**/**MariaDB** and **MSSql**

## Binary stream parameters

`Pooshit.Ocelot.CustomTypes.StreamParameter` supplies a readable stream and its exact remaining length through existing parameter APIs:

```csharp
using FileStream source = File.OpenRead(path);
StreamParameter value = new StreamParameter(source, checked((int)(source.Length - source.Position)));
await entitymanager.Insert<Document>().Columns(d => d.Id, d => d.Content).ExecuteAsync(id, value);
```

PostgreSQL requires a seekable source and sends the original stream without an Ocelot payload buffer. SQLite reads the declared bytes synchronously into a byte array, including for async execution. Other providers reject this carrier. Length is limited to `Int32.MaxValue`; for a seekable source it must equal `Length - Position` when bound. For SQLite nonseekable sources the caller supplies the exact remaining count; premature EOF fails, and bytes beyond that count are not inspected.

The caller owns the stream and keeps it open until execution completes. Binding or execution may advance it, including on failure; rewind or reopen before reusing it. Preparing a fluent operation does not read the stream. Do not access or change the source concurrently with execution.

For PostgreSQL cancellation use the explicit client overload:

```csharp
await client.NonQueryAsync(null, "INSERT INTO document (id, content) VALUES (@1, @2)",
    new object[] { id, value }, cancellationToken);
```

Fluent `ExecuteAsync` takes parameter values and has no cancellation-token overload. SQLite's synchronous materialization does not observe cancellation. An in-database blob copy already uses a scalar subquery:

```csharp
LoadOperation<Source> query = entitymanager.Load<Source>(s => s.Content).Where(s => s.Id == sourceId);
await entitymanager.Update<Target>()
    .Set(t => t.Content == DB.Operation(query).Blob)
    .Where(t => t.Id == targetId).ExecuteAsync();
```

## Entities

To work with the entitymanager you need entities. This means a class with properties which acts as a model for your data. If you don't specify otherwise the entitymanager is automatically using your classname as tablename and the names of the properties as column names.

So a simple entity would look somehow like this

```
public class Entity {
	public long ID { get; set; }
	public string Name { get; set; }
}
```

There is no need for the property ID, but since most use cases have one it is included here as well.

### Type names

A column read as **System.Type** (entity property or type argument) is only used to find a type, never to build one, and an assembly which is not loaded is not loaded just because the text names it. A loaded assembly which forwards the named type to another assembly (`System.Net.Mail.MailMessage, netstandard`) does load that other assembly.

Accepted are plain names (`System.Int32`, `My.Namespace.Outer+Inner`), found in the core library or in Pooshit.Ocelot, and names with the simple name of an assembly which is already loaded (`My.Type, My.Assembly`; version, culture and key token are ignored). A name without a matching type and an empty string read as null. Array, generic, pointer, by-ref and escaped type names and names of assemblies which are not loaded throw **FormatException**.

## Attributes

There are several attributes to specify how your entity is created.

### Primary Key

To create a property as primary key you need to use the **PrimaryKey** attributes

```
public class Entity {
	[PrimaryKey]
	public long ID { get; set; }
	
	public string Name { get; set; }
}
```

### Index

To create an index for a property, use the attribute **Index**. You need to specify a name for the index. Properties which share the same name in their index are included in the same index.

```
public class Entity {
	[PrimaryKey]
	public long ID { get; set; }
	
	[Index("name")]
	public string Name { get; set; }
}
```

### Auto Increment

Properties which shall get an automatically increasing value when creating new entities have to use the attribute **AutoIncrement**

```
public class Entity {
	[PrimaryKey]
	[AutoIncrement]
	public long ID { get; set; }
	
	[Index("name")]
	public string Name { get; set; }
}
```

### Ignore

Properties not to be included in the database scheme for some reason are to be decorated with the **Ignore** attribute.

```
public class Entity {
	[PrimaryKey]
	[AutoIncrement]
	public long ID { get; set; }
	
	[Index("name")]
	public string Name { get; set; }
	
	[Ignore]
	public int SillyNumber { get; set; }
}
```

## Views

The entitymanager works with views like with entities. For creation you have to specify the code which is used to create the view using the **View** attribute . The attribute is used to specify an embedded resource which contains the sql code to create the view. After that you can use the entity manager to work with a view like an entity.

```
[View("Namespace.Resource.sql")]
public class SomeView {
	public string Name {get;set;}
	public int Number {get;set;}
}
```

## Table and Column mapping

If for some reason you don't want to use the name of the property for the columnname or the name of the class for the tablename, for instance you have to access an existing database, you can modify the mapping with attributes.

### Table name

The name of the table of an entity can be specified with the **Table** attribute.

```
[Table("Companies")]
public class LegacyEntity {
}
```

### Column name

The name of the column with represents a property can be specified with the **Column** attribute.

```
[Table("Companies")]
public class LegacyEntity {
	[Column("xa_kr11")]
	public int Number{get;set;}
}
```

## Entity Manager

The Entity Manager provides a fluent API to access your data in the database. This API is oriented at sql syntax.

### Connect to database

The entitymanager only connects to the database when an operation is executed. The connection details are specified when creating the entity manager.

```
EntityManager entitymanager = new EntityManager(DBClient.CreateSQLite("database.db3"));
```

Ocelot sets no timeout on statement execution, so a `Command Timeout` in the connection string does not bound it, although preparing a statement and `COMMIT` still obeyed it in PostgreSQL measurements.

### Creating entity schemes

To work with an entity you have to create the table for that entity at some point. This only works if the entity doesn't exist already.

```
entitymanager.Create<Entity>();
```

### Updating entity schemes

If your entity model changes at some point you can update the scheme in database. This requires all valuetypes to be specified with a default value. When the entity doesn't exist in database, this will create the table. This means you can also use this method to create entities.

```
entitymanager.UpdateScheme<Entity>();
```

### Inserting entities

To insert new entities into the database you have to use the insert method. You have to specify a value for all columns here which don't have a default value or are not automatically incremented.

```
entitymanager.Insert<Entity>().Columns(e=>e.Name).Values("Hans").Execute();
```

Normally this will return the count of the inserted rows but you can also return the id of the inserted row (if there is a valid id column)

```
entitymanager.Insert<Entity>().Columns(e=>e.Name).Values("Hans").ReturnID().Execute();
```

### Updating entities

```
entitymanager.Update<Entity>().Set(e=>e.Name=="Dieter").Where(e=>e.ID==1).Execute();
```

### Deleting entities

```
entitymanager.Delete<Entity>().Execute();
```

Since this will of course delete all of your data in the table a filter is advised.

```
entitymanager.Delete<Entity>().Where(e=>e.Name=="Lisa").Execute();
```

### Loading entities

To load entities from the database use the **LoadEntity** method.

```
entitymanager.LoadEntity<Entity>().Execute();
```

You can of course also specify a filter if you don't want to load all entities from the database.

```
entitymanager.Load<Entity>().Where(e=>e.ID>70 && e.ID<112).Execute();
```

Every further call of `Where` or `Having` on an operation adds a filter. All filters have to match, as if they were combined with AND. This applies to loading, updating and deleting.

```
entitymanager.Load<Entity>().Where(e=>e.ID>70).Where(e=>e.ID<112).Execute();
```

### Loading values of entities

Sometimes you don't need the full entity but just values of an entity

```
entitymanager.Load<Entity>(e=>e.Name).ExecuteSet<string>();
```

**Load** is also used to load values like count or sum

```
entitymanager.Load<Entity>(DBFunction.Count).ExecuteScalar<long>();
```

### Null in filters
A **literal** null on the right side means what it means in C#: `r.X == null` renders `IS NULL`, `r.X != null` renders `IS NOT NULL`.
A **captured** value that is null never matches: `r.X == value` renders `= NULL` and `r.X != value` renders `<> NULL`, both select no row (a delete or update touches nothing). A null on the left side (`null == r.X`) never matches either.
To match null rows when the value is null, choose the predicate before the query:

```csharp
Expression<Func<Job, bool>> filter = value == null ? r => r.X == null : r => r.X == value;
```

To say on purpose that a null value selects nothing, test it in the filter:

```csharp
r => value != null && r.X == value
```

### Lateral joins

`LateralJoin` and `LeftLateralJoin` let you join a correlated subquery that is evaluated once per outer row. This is the natural SQL shape for top-N-per-group queries and other patterns where the inner query depends on outer columns.

```csharp
// Top-1 order per customer (Postgres / MySQL / MSSQL)
if (db.DBInfo.SupportsLateralJoin) {
    var latestOrder = entitymanager.Load<Order>()
        .Where(o => o.CustomerId == DB.Property<Customer>(c => c.Id))
        .OrderBy(new OrderByCriteria(Field.Property<Order>(o => o.OrderDate), false))
        .Limit(1);

    var results = await entitymanager.Load<Customer>()
        .LateralJoin(latestOrder, joinAlias: "recent")
        .ExecuteEntitiesAsync();
}
```

Generated SQL (Postgres):

```sql
SELECT t.* FROM customers AS t
INNER JOIN LATERAL (
  SELECT * FROM orders
  WHERE customer_id = t.id
  ORDER BY order_date DESC
  LIMIT 1
) AS recent ON TRUE
```

**Dialect support:**

| Engine | Rendering |
|---|---|
| Postgres | `INNER JOIN LATERAL` / `LEFT JOIN LATERAL` |
| MySQL 8.0.14+ / MariaDB 10.3+ | `INNER JOIN LATERAL` / `LEFT JOIN LATERAL` |
| MSSQL | `CROSS APPLY` / `OUTER APPLY` |
| SQLite | throws `NotSupportedException` at `Prepare()` time |

Check `IDBInfo.SupportsLateralJoin` before calling `LateralJoin` when your code may run against SQLite. The flag is `false` on `SQLiteInfo` and `true` on all other dialects, so the check serves as a natural branch point for a fallback path in SQLite-backed tests.


## Named common table expressions

Use `AsCte(name)` to name a load and `With(...)` to attach definitions to the outer load in dependency order:

```csharp
CommonTableExpression seed = entitymanager.Load<Node>(n => n.Id)
    .Where(n => n.Id == seedId).AsCte("seed");
CommonTableExpression next = entitymanager.Load<Node>(n => n.Id)
    .Where(n => n.ParentId.In(seed)).AsCte("next");
Node[] nodes = entitymanager.Load<Node>().With(seed, next)
    .Where(n => n.Id.In(next)).ExecuteEntities<Node>().ToArray();
```

Each definition renders and binds its parameters once per statement. References reuse the name through existing `In`, `From` and `Union` APIs (`Union` emits `UNION ALL`). `In` requires a single projected column. Names must be simple identifiers and unique within the outer load, ignoring case; repeated `With` calls append definitions. The body remains mutable until preparation.

Attach definitions only to the outer load. References require registration in that statement, and bodies may reference earlier definitions. Forward or self references, cycles, nested `With` scopes, recursive CTEs, write CTEs and materialization hints are unsupported. Compose the body and outer load using the same database dialect. SQLite and PostgreSQL have execution coverage; MySQL and MSSQL have SQL rendering coverage only.

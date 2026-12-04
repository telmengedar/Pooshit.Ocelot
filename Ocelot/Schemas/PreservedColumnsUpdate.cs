using System;
using System.Collections.Generic;
using System.Linq;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Errors;
using Pooshit.Ocelot.Info;

namespace Pooshit.Ocelot.Schemas;

internal static class PreservedColumnsUpdate {

    internal static PreparedOperation[] Prepare(IDBClient client, string table, string[] unknown,
        IEnumerable<ColumnDescriptor> missing, bool altered, IEnumerable<IndexDescriptor> existingIndices,
        IEnumerable<IndexDescriptor> requestedIndices, IEnumerable<UniqueDescriptor> existingUniques, IEnumerable<UniqueDescriptor> requestedUniques) {
        ColumnDescriptor[] additions = missing.ToArray();
        bool changedIndex = (requestedIndices ?? []).Any(requested => !(existingIndices ?? []).Any(existing =>
            existing.Name == requested.Name && existing.Columns.SequenceEqual(requested.Columns)
            && string.Equals(IndexType(client, existing.Type), IndexType(client, requested.Type), StringComparison.OrdinalIgnoreCase)));
        bool changedUnique = (requestedUniques ?? []).Any(requested => !(existingUniques ?? []).Contains(requested));
        if (altered || changedIndex || changedUnique || additions.Any(c => c.PrimaryKey || c.AutoIncrement || c.IsUnique || (c.NotNull && c.DefaultValue == null)))
            throw new SchemaException($"Cannot automatically update table '{table}' while preserving unknown columns [{string.Join(", ", unknown)}]: requested column or metadata change requires a deliberate migration.");

        return additions.Select(column => new AlterTableOperation(client, table).Add(column).Prepare()).ToArray();
    }

    static string IndexType(IDBClient client, string type) {
        return string.IsNullOrEmpty(type) && client.DBInfo is PostgreInfo ? "btree" : type ?? "";
    }
}

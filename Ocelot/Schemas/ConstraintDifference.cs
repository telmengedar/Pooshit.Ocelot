using System;
using System.Collections.Generic;
using System.Linq;
using Pooshit.Ocelot.Info;

namespace Pooshit.Ocelot.Schemas;

/// <summary>
/// difference between the indices and unique constraints of a table in database and in its model
/// </summary>
class ConstraintDifference {

    /// <summary>
    /// creates a new <see cref="ConstraintDifference"/>
    /// </summary>
    /// <param name="dbInfo">dialect of the database</param>
    /// <param name="table">name of the table</param>
    /// <param name="existingIndices">indices found in database</param>
    /// <param name="targetIndices">indices of the model</param>
    /// <param name="existingUniques">unique constraints found in database</param>
    /// <param name="targetUniques">unique constraints of the model</param>
    /// <param name="targetColumns">columns of the model</param>
    /// <param name="compareIndexTypes">whether a differing index type alters an index</param>
    public ConstraintDifference(IDBInfo dbInfo, string table, IReadOnlyCollection<IndexDescriptor> existingIndices, IEnumerable<IndexDescriptor> targetIndices,
                                IEnumerable<UniqueDescriptor> existingUniques, IEnumerable<UniqueDescriptor> targetUniques, IEnumerable<ColumnDescriptor> targetColumns, bool compareIndexTypes) {
        Dictionary<string, IndexDescriptor> targets = new();
        foreach (IndexDescriptor index in targetIndices)
            targets[dbInfo.GetStoredIndexName(table, index.Name)] = index;
        HashSet<string> existingNames = new();
        foreach (IndexDescriptor index in existingIndices) {
            string name = dbInfo.GetStoredIndexName(table, index.Name);
            existingNames.Add(name);
            if (!targets.TryGetValue(name, out IndexDescriptor target))
                ObsoleteIndices.Add(index);
            else if (!target.Columns.SequenceEqual(index.Columns) || compareIndexTypes && IsTypeChanged(index.Type, target.Type))
                AlteredIndices.Add(target);
        }

        MissingIndices.AddRange(targets.Where(t => !existingNames.Contains(t.Key)).Select(t => t.Value));

        HashSet<string> primaryKeys = new(targetColumns.Where(c => c.PrimaryKey).Select(c => c.Name));
        bool IsCoveredByPrimaryKey(UniqueDescriptor unique) => unique.Columns.Length == 1 && primaryKeys.Contains(unique.Columns[0]);
        List<UniqueDescriptor> existing = existingUniques.Where(u => !IsCoveredByPrimaryKey(u)).ToList();
        List<UniqueDescriptor> targeted = targetUniques.Where(u => !IsCoveredByPrimaryKey(u)).ToList();
        ObsoleteUniques.AddRange(existing.Except(targeted));
        MissingUniques.AddRange(targeted.Except(existing));
    }

    /// <summary>
    /// indices of the model which don't exist in database
    /// </summary>
    public List<IndexDescriptor> MissingIndices { get; } = new();

    /// <summary>
    /// indices which exist in database with another definition than in the model
    /// </summary>
    public List<IndexDescriptor> AlteredIndices { get; } = new();

    /// <summary>
    /// indices of the database which are not part of the model
    /// </summary>
    public List<IndexDescriptor> ObsoleteIndices { get; } = new();

    /// <summary>
    /// unique constraints of the model which don't exist in database
    /// </summary>
    public List<UniqueDescriptor> MissingUniques { get; } = new();

    /// <summary>
    /// unique constraints of the database which are not part of the model
    /// </summary>
    public List<UniqueDescriptor> ObsoleteUniques { get; } = new();

    /// <summary>
    /// whether database and model declare the same indices and unique constraints
    /// </summary>
    public bool IsEmpty => MissingIndices.Count == 0 && AlteredIndices.Count == 0 && ObsoleteIndices.Count == 0 && MissingUniques.Count == 0 && ObsoleteUniques.Count == 0;

    static bool IsTypeChanged(string existing, string target) {
        return !string.IsNullOrEmpty(existing) && !string.Equals(existing, string.IsNullOrEmpty(target) ? "btree" : target, StringComparison.OrdinalIgnoreCase);
    }
}

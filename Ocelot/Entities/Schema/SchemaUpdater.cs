using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Entities.Attributes;
using Pooshit.Ocelot.Entities.Descriptors;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Extern;
using Pooshit.Ocelot.Info;
using Pooshit.Ocelot.Schemas;

namespace Pooshit.Ocelot.Entities.Schema {

    /// <summary>
    /// updates database schemata
    /// </summary>
    public class SchemaUpdater {
        readonly EntityDescriptorCache modelcache;
        readonly SchemaCreator creator;

        /// <summary>
        /// creates a new <see cref="SchemaUpdater"/>
        /// </summary>
        /// <param name="modelcache">access to entity models</param>
        public SchemaUpdater(EntityDescriptorCache modelcache) {
            this.modelcache = modelcache;
            creator = new SchemaCreator(modelcache);
        }

        /// <summary>
        /// updates the schema of the specified type
        /// </summary>
        /// <typeparam name="T">schema type to update</typeparam>
        /// <param name="client">database connection</param>
        /// <param name="datasource">table from which to update schema (optional)</param>
        public void Update<T>(IDBClient client, string datasource = null) {
            SchemaDescriptor schema = datasource == null ? client.DBInfo.GetSchema(client, modelcache.Get<T>().TableName) : client.DBInfo.GetSchema(client, datasource);
            Update<T>(client, schema);
        }

        /// <summary>
        /// updates the schema of the specified type
        /// </summary>
        /// <typeparam name="T">schema type to update</typeparam>
        /// <param name="client">database connection</param>
        /// <param name="schema">schema to use to update</param>
        public void Update<T>(IDBClient client, SchemaDescriptor schema) {
            if(schema is ViewDescriptor descriptor)
                UpdateView<T>(client, descriptor);
            else if(schema is TableDescriptor tableDescriptor)
                UpdateTable<T>(client, tableDescriptor);
            else
                throw new("Invalid descriptor type");
        }

        /// <summary>
        /// extract view creation sql from CREATE VIEW content
        /// </summary>
        /// <param name="text">text from which to extract sql</param>
        /// <returns>extracted text</returns>
        public string GetViewCreationSql(string text) {
            Match match = Regex.Match(text, "^CREATE[\\s]+VIEW[\\s]+[a-zA-Z0-9_-]+[\\s]+AS[\\s]+(?<sql>.*)", RegexOptions.Singleline);
            if(match.Success)
                return match.Groups["sql"].Value;
            return null;
        }

        void UpdateView<T>(IDBClient client, ViewDescriptor view) {
            if(client.DBInfo.IsViewUnchanged(client, view, ViewAttribute.GetViewDefinition(typeof(T))))
                return;

            client.DBInfo.DropView(client, view);
            creator.Create(typeof(T), client);
        }

        static string GetTargetType(IDBInfo dbinfo, EntityColumnDescriptor column) {
            return VectorAttribute.GetColumnType(column.Property, dbinfo) ?? dbinfo.GetDBType(column.Property.PropertyType, SizeAttribute.GetLength(column.Property));
        }

        void UpdateTable<T>(IDBClient client, TableDescriptor currentschema) {
            Logger.Info(this, $"Checking schema of '{typeof(T).Name}'");

            EntityDescriptor descriptor = modelcache.Get<T>();

            List<EntityColumnDescriptor> missing = [];
            List<EntityColumnDescriptor> altered = [];
            List<string> obsolete = [];

            missing.AddRange(descriptor.Columns.Where(c => currentschema.Columns.All(sc => sc.Name != c.Name)));
            missing.ForEach(c => Logger.Info(this, $"Detected missing column '{c.Name}'"));
            foreach(ColumnDescriptor column in currentschema.Columns) {
                EntityColumnDescriptor entitycolumn = descriptor.Columns.FirstOrDefault(c => c.Name == column.Name);
                if(entitycolumn == null) {
                    Logger.Info(this, $"Detected obsolete column '{column.Name}'");
                    obsolete.Add(column.Name);
                }
                else if(!client.DBInfo.IsColumnUnchanged(column, entitycolumn, GetTargetType(client.DBInfo, entitycolumn))) {
                    Logger.Info(this, $"Detected altered column '{entitycolumn.Name}'", $"New -> {entitycolumn} {GetTargetType(client.DBInfo, entitycolumn)}\r\nOld -> {column} {column.Type}");
                    altered.Add(entitycolumn);
                }
            }

            ConstraintDifference constraints = new(client.DBInfo, descriptor.TableName, currentschema.Indices, descriptor.Indices, currentschema.Uniques, descriptor.Uniques, descriptor.Columns, false);

            if(obsolete.Count == 0 && missing.Count == 0 && altered.Count == 0 && constraints.IsEmpty)
                return;

            bool recreatetable = client.DBInfo.MustRecreateTable(obsolete.ToArray(), altered.ToArray(), missing.ToArray(), currentschema, descriptor);

            if(recreatetable) {
                RecreateTable(client, currentschema, descriptor);
            }
            else {
                using Transaction transaction = client.Transaction();
                if(obsolete.Count > 0 || missing.Count > 0 || altered.Count > 0) {
                    AlterTableOperation alteroperation = new(client, descriptor.TableName);
                    alteroperation.Drop(obsolete.ToArray());
                    alteroperation.Add(missing.ToArray());
                    alteroperation.Modify(altered.ToArray());
                    alteroperation.Prepare().Execute(transaction);
                }

                UpdateIndices(client, descriptor, constraints, transaction);
                UpdateUniques(client, descriptor, constraints, missing, transaction);

                transaction?.Commit();
            }
        }

        void RecreateTable(IDBClient client, TableDescriptor olddescriptor, EntityDescriptor newdescriptor) {
            IdentifierGuard.Qualified(olddescriptor.Name, "table");

            string appendix = "_original";

            using Transaction transaction = client.Transaction();

            // check if an old backup table exists for whatever reason
            if(client.DBInfo.CheckIfTableExists(client, "{olddescriptor.Name}{appendix}", transaction))
                client.NonQuery(transaction, $"DROP TABLE {olddescriptor.Name}{appendix}");

            client.NonQuery(transaction, $"ALTER TABLE {olddescriptor.Name} RENAME TO {olddescriptor.Name}{appendix}");

            ColumnDescriptor[] remainingcolumns = olddescriptor.Columns.Where(c => newdescriptor.Columns.Any(c1 => c1.Name == c.Name)).ToArray();
            EntityColumnDescriptor[] newcolumns = newdescriptor.Columns.Where(c => c.NotNull && !c.AutoIncrement && c.DefaultValue == null && olddescriptor.Columns.All(o => o.Name != c.Name)).ToArray();
            string columnlist = string.Join(", ", remainingcolumns.Select(c => client.DBInfo.MaskColumn(c.Name)));
            string newcolumnlist = string.Join(", ", newcolumns.Select(c => client.DBInfo.MaskColumn(c.Name)));
            creator.CreateTable(client, newdescriptor, transaction);

            // transfer data to new table
            if(newcolumns.Length == 0)
                client.NonQuery(transaction, $"INSERT INTO {newdescriptor.TableName} ({columnlist}) SELECT {columnlist} FROM {olddescriptor.Name}{appendix}");
            else {
                // new schema has columns which mustn't be null
                OperationPreparator operation = new OperationPreparator();
                operation.AppendText($"INSERT INTO {newdescriptor.TableName} ({columnlist},{newcolumnlist}) SELECT {columnlist}");
                foreach(EntityColumnDescriptor column in newcolumns) {
                    operation.AppendText(",");
                    if(column.DefaultValue != null)
                        operation.AppendParameter(column.DefaultValue);
                    else
                        operation.AppendParameter(column.CreateDefaultValue());
                }

                operation.AppendText($"FROM {olddescriptor.Name}{appendix}");
                operation.GetOperation(client, false).Execute(transaction);
            }

            // remove old data
            client.NonQuery(transaction, $"DROP TABLE {olddescriptor.Name}{appendix}");
            transaction?.Commit();
        }

        void UpdateUniques(IDBClient client, EntityDescriptor newschema, ConstraintDifference constraints, IReadOnlyCollection<EntityColumnDescriptor> addedColumns, Transaction transaction) {
            foreach(UniqueDescriptor add in constraints.MissingUniques.Where(u => u.Columns.Length > 1 || !addedColumns.Any(c => c.IsUnique && c.Name == u.Columns[0])))
                client.NonQuery(transaction, $"ALTER TABLE {newschema.TableName} ADD UNIQUE ({string.Join(",", add.Columns.Select(c => client.DBInfo.MaskColumn(c)))});");
        }

        void UpdateIndices(IDBClient client, EntityDescriptor newschema, ConstraintDifference constraints, Transaction transaction) {
            if(constraints.AlteredIndices.Count > 0) {
                Logger.Info(this, $"Detected altered index definition for '{string.Join(", ", constraints.AlteredIndices.Select(i => i.Name))}'");
                creator.CreateIndices(client, newschema.TableName, constraints.AlteredIndices, transaction);
            }

            if(constraints.MissingIndices.Count > 0) {
                Logger.Info(this, $"Detected missing index '{string.Join(", ", constraints.MissingIndices.Select(c => c.Name))}'");
                creator.CreateIndices(client, newschema.TableName, constraints.MissingIndices, transaction);
            }
        }
    }
}
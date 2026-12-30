using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Tests.Entities;
using Pooshit.Ocelot.Tokens;

namespace Pooshit.Ocelot.Tests.Data;

/// <summary>
/// every join call of the typed and untyped load operation, to be chained before or after From and Union
/// </summary>
public static class JoinStateCases {
    static readonly string[] INNER_ROWS = ["Extra", "Heinz"];
    static readonly string[] OUTER_ROWS = ["Extra", "Heinz", "Otto"];

    static IEnumerable<(string Name, Func<IEntityManager, LoadOperation<UnionA>, LoadOperation<UnionA>> Join, string[] Rows)> Typed {
        get {
            yield return ("Join", (_, o) => o.Join<UnionB>((a, b) => a.Name == b.Name, "u"), INNER_ROWS);
            yield return ("LeftJoin", (_, o) => o.LeftJoin<UnionB>((a, b) => a.Name == b.Name, "u"), OUTER_ROWS);
            yield return ("JoinOperation", (e, o) => o.Join(Names(e), a => DB.Property<UnionB>(b => b.Name, "u") == DB.Property<UnionA>(x => x.Name, "t"), "u"), INNER_ROWS);
            yield return ("LeftJoinOperation", (e, o) => o.LeftJoin(Names(e), a => DB.Property<UnionB>(b => b.Name, "u") == DB.Property<UnionA>(x => x.Name, "t"), "u"), OUTER_ROWS);
        }
    }

    static IEnumerable<(string Name, Func<IEntityManager, LoadOperation<UnionA>, LoadOperation<UnionA>> Join, string[] Rows)> TypedLateral {
        get {
            yield return ("LateralJoin", (e, o) => o.LateralJoin(Single(e)), OUTER_ROWS);
            yield return ("LateralJoinTyped", (e, o) => o.LateralJoin<UnionB>(Single(e)), OUTER_ROWS);
            yield return ("LeftLateralJoin", (e, o) => o.LeftLateralJoin(Single(e)), OUTER_ROWS);
            yield return ("LeftLateralJoinTyped", (e, o) => o.LeftLateralJoin<UnionB>(Single(e)), OUTER_ROWS);
        }
    }

    static IEnumerable<(string Name, Func<IEntityManager, LoadOperation, ILoadOperation> Join, string[] Rows)> Untyped {
        get {
            yield return ("Join", (_, o) => o.Join<UnionB>(b => DB.Property<UnionB>(x => x.Name, "u") == DB.Property<UnionA>(x => x.Name, "t"), "u"), INNER_ROWS);
            yield return ("LeftJoin", (_, o) => o.LeftJoin<UnionB>(b => DB.Property<UnionB>(x => x.Name, "u") == DB.Property<UnionA>(x => x.Name, "t"), "u"), OUTER_ROWS);
            yield return ("JoinOperation", (e, o) => o.Join(Names(e), () => DB.Property<UnionB>(x => x.Name, "u") == DB.Property<UnionA>(x => x.Name, "t"), "u"), INNER_ROWS);
            yield return ("LeftJoinOperation", (e, o) => o.LeftJoin(Names(e), () => DB.Property<UnionB>(x => x.Name, "u") == DB.Property<UnionA>(x => x.Name, "t"), "u"), OUTER_ROWS);
        }
    }

    static IEnumerable<(string Name, Func<IEntityManager, LoadOperation, ILoadOperation> Join, string[] Rows)> UntypedLateral {
        get {
            yield return ("LateralJoin", (e, o) => o.LateralJoin(Single(e)), OUTER_ROWS);
            yield return ("LeftLateralJoin", (e, o) => o.LeftLateralJoin(Single(e)), OUTER_ROWS);
        }
    }

    /// <summary>
    /// typed join calls supported by every dialect
    /// </summary>
    public static IEnumerable<TestCaseData> TypedJoins => Typed.Select(c => new TestCaseData(c.Join, c.Rows).SetArgDisplayNames(c.Name));

    /// <summary>
    /// typed lateral join calls
    /// </summary>
    public static IEnumerable<TestCaseData> TypedLateralJoins => TypedLateral.Select(c => new TestCaseData(c.Join, c.Rows).SetArgDisplayNames(c.Name));

    /// <summary>
    /// untyped join calls supported by every dialect
    /// </summary>
    public static IEnumerable<TestCaseData> UntypedJoins => Untyped.Select(c => new TestCaseData(c.Join, c.Rows).SetArgDisplayNames(c.Name));

    /// <summary>
    /// untyped lateral join calls
    /// </summary>
    public static IEnumerable<TestCaseData> UntypedLateralJoins => UntypedLateral.Select(c => new TestCaseData(c.Join, c.Rows).SetArgDisplayNames(c.Name));

    static LoadOperation<UnionB> Names(IEntityManager entitymanager) {
        return entitymanager.Load<UnionB>(b => b.Name);
    }

    static LoadOperation<UnionB> Single(IEntityManager entitymanager) {
        return entitymanager.Load<UnionB>(b => b.NumberOfDoom).Where(b => b.NumberOfDoom == 12);
    }

    static LoadOperation<UnionA> Source(IEntityManager entitymanager) {
        return entitymanager.Load<UnionA>(a => a.Name).Where(a => a.Number > 1);
    }

    static LoadOperation<UnionB> Appended(IEntityManager entitymanager) {
        return entitymanager.Load<UnionB>(b => b.Name).Where(b => b.NumberOfDoom == 2);
    }

    /// <summary>
    /// creates the tables and rows the cases load
    /// </summary>
    /// <param name="entitymanager">entity manager of an empty database</param>
    public static void Store(IEntityManager entitymanager) {
        entitymanager.UpdateSchema<UnionA>();
        entitymanager.UpdateSchema<UnionB>();
        entitymanager.Insert<UnionA>().Columns(a => a.Name, a => a.Number).Execute("Heinz", 7);
        entitymanager.Insert<UnionA>().Columns(a => a.Name, a => a.Number).Execute("Hina", 1);
        entitymanager.Insert<UnionA>().Columns(a => a.Name, a => a.Number).Execute("Otto", 9);
        entitymanager.Insert<UnionB>().Columns(b => b.Name, b => b.NumberOfDoom).Execute("Heinz", 12);
        entitymanager.Insert<UnionB>().Columns(b => b.Name, b => b.NumberOfDoom).Execute("Hina", 3);
        entitymanager.Insert<UnionB>().Columns(b => b.Name, b => b.NumberOfDoom).Execute("Extra", 2);
    }

    /// <summary>
    /// typed load with From and Union specified ahead of the join call
    /// </summary>
    /// <param name="entitymanager">entity manager creating the loads</param>
    /// <param name="join">join call to apply to the typed load operation</param>
    /// <returns>typed load operation carrying the join, From and Union</returns>
    public static LoadOperation<UnionA> SpecifiedBeforeJoin(IEntityManager entitymanager, Func<IEntityManager, LoadOperation<UnionA>, LoadOperation<UnionA>> join) {
        return join(entitymanager, entitymanager.Load<UnionA>(a => a.Name).From(Source(entitymanager)).Union(Appended(entitymanager)));
    }

    /// <summary>
    /// typed load with From and Union specified after the join call
    /// </summary>
    /// <param name="entitymanager">entity manager creating the loads</param>
    /// <param name="join">join call to apply to the typed load operation</param>
    /// <returns>typed load operation carrying the join, From and Union</returns>
    public static LoadOperation<UnionA> SpecifiedAfterJoin(IEntityManager entitymanager, Func<IEntityManager, LoadOperation<UnionA>, LoadOperation<UnionA>> join) {
        return join(entitymanager, entitymanager.Load<UnionA>(a => a.Name)).From(Source(entitymanager)).Union(Appended(entitymanager));
    }

    /// <summary>
    /// untyped load with From and Union specified ahead of the join call
    /// </summary>
    /// <param name="entitymanager">entity manager creating the loads</param>
    /// <param name="join">join call to apply to the untyped load operation</param>
    /// <returns>untyped load operation carrying the join, From and Union</returns>
    public static ILoadOperation SpecifiedBeforeJoin(IEntityManager entitymanager, Func<IEntityManager, LoadOperation, ILoadOperation> join) {
        LoadOperation operation = entitymanager.Load(DB.Property<UnionA>(a => a.Name, "t")).From(Source(entitymanager));
        operation.Union(Appended(entitymanager));
        return join(entitymanager, operation);
    }

    /// <summary>
    /// untyped load with From and Union specified after the join call
    /// </summary>
    /// <param name="entitymanager">entity manager creating the loads</param>
    /// <param name="join">join call to apply to the untyped load operation</param>
    /// <returns>untyped load operation carrying the join, From and Union</returns>
    public static ILoadOperation SpecifiedAfterJoin(IEntityManager entitymanager, Func<IEntityManager, LoadOperation, ILoadOperation> join) {
        LoadOperation joined = (LoadOperation)join(entitymanager, entitymanager.Load(DB.Property<UnionA>(a => a.Name, "t")));
        return joined.From(Source(entitymanager)).Union(Appended(entitymanager));
    }
}

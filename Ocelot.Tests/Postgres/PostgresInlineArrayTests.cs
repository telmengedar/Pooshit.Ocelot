using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Entities.Operations;
using Pooshit.Ocelot.Entities.Operations.Prepared;
using Pooshit.Ocelot.Extensions;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;

namespace Pooshit.Ocelot.Tests.Postgres;

[TestFixture, Parallelizable]
public class PostgresInlineArrayTests {

    static async Task<EntityManager> CreateWords(PostgresTestDatabase database) {
        EntityManager entitymanager = new(database.CreateClient());
        entitymanager.Create<Word>();
        PreparedOperation insert = entitymanager.Insert<Word>()
                                                .Columns(w => w.LanguageId, w => w.Text, w => w.Class, w => w.Flags, w => w.ContextId)
                                                .Prepare();
        await insert.ExecuteAsync(1L, "first", 1, 0, null);
        await insert.ExecuteAsync(1L, "second", 2, 0, 5L);
        return entitymanager;
    }

    static async Task<string[]> Texts(LoadOperation<Word> operation) {
        Word[] words = await operation.ExecuteEntitiesAsync().ToArray();
        return words.Select(w => w.Text).ToArray();
    }

    [Test, Parallelizable]
    public async Task ExecuteEntitiesAsync_SeveralNullsInInlineArray_MatchesNoRow() {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = await CreateWords(database);
        long? filter = null;

        string[] result = await Texts(entitymanager.Load<Word>().Where(w => new[] { filter, filter }.Contains(w.ContextId) || w.Class == 1));

        Assert.That(result, Is.EqualTo(new[] { "first" }));
    }

    [Test, Parallelizable]
    public async Task ExecuteEntitiesAsync_ComparisonAgainstSeveralValues_ReturnsEveryMatchingRow() {
        using PostgresTestDatabase database = new();
        EntityManager entitymanager = new(database.CreateClient());
        entitymanager.Create<FlagPair>();
        PreparedOperation insert = entitymanager.Insert<FlagPair>().Columns(p => p.Flag, p => p.Other).Prepare();
        await insert.ExecuteAsync(true, true);
        await insert.ExecuteAsync(false, false);
        await insert.ExecuteAsync(true, false);

        FlagPair[] result = await entitymanager.Load<FlagPair>()
                                               .Where(p => new[] { true, false }.Contains(p.Flag == p.Other))
                                               .ExecuteEntitiesAsync()
                                               .ToArray();

        Assert.That(result, Has.Length.EqualTo(3));
    }
}

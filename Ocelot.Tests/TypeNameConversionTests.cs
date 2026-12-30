using System;
using System.Linq;
using NUnit.Framework;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Entities;

namespace Pooshit.Ocelot.Tests;

/// <summary>
/// reading stored type names into <see cref="Type"/>
/// </summary>
[TestFixture, Parallelizable]
public class TypeNameConversionTests {

    static IEntityManager CreateDatabase(string typename) {
        IEntityManager database = TestData.CreateEntityManager();
        database.DBClient.NonQuery("CREATE TABLE typeholder (kind TEXT)");
        database.DBClient.NonQuery("INSERT INTO typeholder (kind) VALUES (@1)", typename);
        return database;
    }

    static Type ReadScalar(string typename) {
        return CreateDatabase(typename).Load<TypeHolder>(h => h.Kind).ExecuteScalar<Type>();
    }

    static bool IsLoaded(string assemblyname) {
        return AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetName().Name == assemblyname);
    }

    [TestCase("System.Int32[]")]
    [TestCase("System.Int32[][][]")]
    [TestCase("System.Int32[")]
    [TestCase("System.Int32]")]
    [TestCase("System.Int32*")]
    [TestCase("System.Int32&")]
    [TestCase("System.Int\\32")]
    [TestCase("System.Nullable`1[[System.Int32]]")]
    [TestCase("System.Nullable`1[[System.Nullable`1[[System.Int32]]]]")]
    [TestCase("System.Int32[], Pooshit.Not.There")]
    [Parallelizable]
    public void ExecuteScalar_ConstructedOrEscapedTypeName_ThrowsFormatException(string typename) {
        FormatException exception = Assert.Throws<FormatException>(() => ReadScalar(typename));

        Assert.That(exception.Message, Does.StartWith("Array, generic").And.Not.Contain(typename));
    }

    [TestCase("System.Int32", typeof(int))]
    [TestCase("  System.Int32", typeof(int))]
    [TestCase("System.Environment+SpecialFolder", typeof(Environment.SpecialFolder))]
    [TestCase("Pooshit.Ocelot.Entities.EntityManager", typeof(EntityManager))]
    [TestCase("System.Int32, System.Private.CoreLib", typeof(int))]
    [TestCase("System.Int32, system.private.corelib", typeof(int))]
    [TestCase("System.Int32, System.Private.CoreLib, Version=1.2.3.4, Culture=de, PublicKeyToken=0000000000000000", typeof(int))]
    [TestCase("System.Int32, System.Private.CoreLib , Version=1.2.3.4", typeof(int))]
    [TestCase("Pooshit.Ocelot.Tests.Entities.TypeHolder, Ocelot.Tests", typeof(TypeHolder))]
    [Parallelizable]
    public void ExecuteScalar_PlainTypeName_ReturnsType(string typename, Type expected) {
        Type result = ReadScalar(typename);

        Assert.That(result, Is.EqualTo(expected));
    }

    [TestCase("")]
    [TestCase("Pooshit.Not.There")]
    [TestCase("Pooshit.Ocelot.Tests.Entities.TypeHolder")]
    [TestCase("system.int32")]
    [TestCase("Pooshit.Not.There, System.Private.CoreLib")]
    [TestCase(", System.Private.CoreLib")]
    [TestCase("System.Int32, Ocelot.Tests")]
    [TestCase("Pooshit.Ocelot.Entities.EntityManager, System.Private.CoreLib")]
    [Parallelizable]
    public void ExecuteScalar_TypeNameWithoutMatchingType_ReturnsNull(string typename) {
        Type result = ReadScalar(typename);

        Assert.That(result, Is.Null);
    }

    [TestCase("System.Net.Mail.SmtpClient, System.Net.Mail", "System.Net.Mail")]
    [TestCase("Pooshit.Not.There, Pooshit.Not.There.Assembly", "Pooshit.Not.There.Assembly")]
    [TestCase("System.Int32, System.Private", "System.Private")]
    [Parallelizable]
    public void ExecuteScalar_AssemblyNotLoaded_ThrowsFormatExceptionWithoutLoading(string typename, string assemblyname) {
        Assert.That(IsLoaded(assemblyname), Is.False);

        FormatException exception = Assert.Throws<FormatException>(() => ReadScalar(typename));

        Assert.That(exception.Message, Does.StartWith("Types of assemblies").And.Not.Contain(assemblyname));
        Assert.That(IsLoaded(assemblyname), Is.False);
    }

    [Test, Parallelizable]
    public void ExecuteEntity_PlainTypeName_SetsProperty() {
        IEntityManager database = CreateDatabase("System.Int32");

        TypeHolder result = database.Load<TypeHolder>().ExecuteEntity();

        Assert.That(result.Kind, Is.EqualTo(typeof(int)));
    }

    [Test, Parallelizable]
    public void ExecuteEntity_ArrayTypeName_ThrowsFormatException() {
        IEntityManager database = CreateDatabase("System.Int32[][][]");

        Assert.Throws<FormatException>(() => database.Load<TypeHolder>().ExecuteEntity());
    }

    [Test, Parallelizable]
    public void ExecuteEntityAsync_ArrayTypeName_ThrowsFormatException() {
        IEntityManager database = CreateDatabase("System.Int32[][][]");

        Assert.ThrowsAsync<FormatException>(() => database.Load<TypeHolder>().ExecuteEntityAsync());
    }
}

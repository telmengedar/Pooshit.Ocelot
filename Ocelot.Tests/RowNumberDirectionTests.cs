using System;
using System.Linq.Expressions;
using NUnit.Framework;
using Pooshit.Ocelot.Entities;
using Pooshit.Ocelot.Tests.Data;
using Pooshit.Ocelot.Tests.Models;
using Pooshit.Ocelot.Tokens;

namespace Pooshit.Ocelot.Tests;

[TestFixture, Parallelizable]
public class RowNumberDirectionTests {

    static string Render(Expression<Func<ValueModel, object>> column) {
        IEntityManager database = TestData.CreateEntityManager();
        return database.Load<ValueModel>(column).Prepare().CommandText;
    }

    static bool Invert(bool value) {
        return !value;
    }

    [Test, Parallelizable]
    public void RowNumber_LiteralDirection_RendersThatDirection() {
        Assert.That(Render(v => DB.RowNumber(v.Integer, true)), Is.EqualTo("SELECT ROW_NUMBER() OVER( ORDER BY [integer] ) FROM valuemodel"));
        Assert.That(Render(v => DB.RowNumber(v.Integer, false)), Is.EqualTo("SELECT ROW_NUMBER() OVER( ORDER BY [integer] DESC ) FROM valuemodel"));
    }

    [TestCase(true), TestCase(false), Parallelizable]
    public void RowNumber_LocalDirection_RendersLikeTheLiteral(bool ascending) {
        string expected = ascending ? Render(v => DB.RowNumber(v.Integer, true)) : Render(v => DB.RowNumber(v.Integer, false));

        Assert.That(Render(v => DB.RowNumber(v.Integer, ascending)), Is.EqualTo(expected));
    }

    [TestCase(true), TestCase(false), Parallelizable]
    public void RowNumber_FieldDirection_RendersLikeTheLiteral(bool ascending) {
        ValueTuple<bool> direction = new(ascending);
        string expected = ascending ? Render(v => DB.RowNumber(v.Integer, true)) : Render(v => DB.RowNumber(v.Integer, false));

        Assert.That(Render(v => DB.RowNumber(v.Integer, direction.Item1)), Is.EqualTo(expected));
    }

    [TestCase(true), TestCase(false), Parallelizable]
    public void RowNumber_PropertyDirection_RendersLikeTheLiteral(bool ascending) {
        Tuple<bool> direction = new(ascending);
        string expected = ascending ? Render(v => DB.RowNumber(v.Integer, true)) : Render(v => DB.RowNumber(v.Integer, false));

        Assert.That(Render(v => DB.RowNumber(v.Integer, direction.Item1)), Is.EqualTo(expected));
    }

    [TestCase(true), TestCase(false), Parallelizable]
    public void RowNumber_ComputedDirection_RendersLikeTheLiteral(bool ascending) {
        bool descending = !ascending;
        string expected = ascending ? Render(v => DB.RowNumber(v.Integer, true)) : Render(v => DB.RowNumber(v.Integer, false));

        Assert.That(Render(v => DB.RowNumber(v.Integer, !descending)), Is.EqualTo(expected));
        Assert.That(Render(v => DB.RowNumber(v.Integer, Invert(descending))), Is.EqualTo(expected));
        Assert.That(Render(v => DB.RowNumber(v.Integer, descending == false)), Is.EqualTo(expected));
    }

    [TestCase(true, "SELECT ROW_NUMBER() OVER( PARTITION BY [integer] & @1 ORDER BY [single] ) FROM valuemodel"),
     TestCase(false, "SELECT ROW_NUMBER() OVER( PARTITION BY [integer] & @1 ORDER BY [single] DESC ) FROM valuemodel"), Parallelizable]
    public void RowNumber_PartitionedWithLocalDirection_RendersThatDirection(bool ascending, string expected) {
        Assert.That(Render(v => DB.RowNumber(v.Integer & 1, v.Single, ascending)), Is.EqualTo(expected));
    }

    [TestCase(true, "SELECT ROW_NUMBER() OVER( ORDER BY [integer] ) FROM valuemodel"),
     TestCase(false, "SELECT ROW_NUMBER() OVER( ORDER BY [integer] DESC ) FROM valuemodel"), Parallelizable]
    public void RowNumber_FieldOverloadWithLocalDirection_RendersThatDirection(bool ascending, string expected) {
        Assert.That(Render(v => DB.RowNumber(DB.Column("integer"), ascending)), Is.EqualTo(expected));
    }

    [TestCase(true, "SELECT ROW_NUMBER() OVER( PARTITION BY [single] ORDER BY [integer] ) FROM valuemodel"),
     TestCase(false, "SELECT ROW_NUMBER() OVER( PARTITION BY [single] ORDER BY [integer] DESC ) FROM valuemodel"), Parallelizable]
    public void RowNumber_PartitionedFieldOverloadWithLocalDirection_RendersThatDirection(bool ascending, string expected) {
        Assert.That(Render(v => DB.RowNumber(DB.Column("single"), DB.Column("integer"), ascending)), Is.EqualTo(expected));
    }

    [Test, Parallelizable]
    public void RowNumber_ColumnDependentDirection_Throws() {
        Assert.Throws<InvalidOperationException>(() => Render(v => DB.RowNumber(v.Integer, v.Integer > 3)));
    }
}

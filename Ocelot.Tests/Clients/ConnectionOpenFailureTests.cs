using System;
using System.Data;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;
using Moq;
using Moq.Protected;
using NUnit.Framework;
using Pooshit.Ocelot.Clients;
using Pooshit.Ocelot.Info;

namespace Pooshit.Ocelot.Tests.Clients;

[TestFixture, Parallelizable]
public class ConnectionOpenFailureTests {

    static Mock<DbConnection> CreateUnopenableConnection(Exception failure) {
        Mock<DbConnection> connection = new();
        connection.SetupGet(c => c.State).Returns(ConnectionState.Closed);
        connection.Setup(c => c.Open()).Throws(failure);
        connection.Setup(c => c.OpenAsync(It.IsAny<CancellationToken>())).Returns(Task.FromException(failure));
        return connection;
    }

    static void VerifyDisposed(Mock<DbConnection> connection, Times times) {
        connection.Protected().Verify("Dispose", times, ItExpr.IsAny<bool>());
    }

    [Test, Parallelizable]
    public void Connect_OpenFails_DisposesConnection() {
        InvalidOperationException failure = new("open failed");
        Mock<DbConnection> connection = CreateUnopenableConnection(failure);
        IDBClient client = ClientFactory.Create(() => connection.Object, new PostgreInfo(), true);

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => client.Connection.Connect());

        Assert.That(error, Is.SameAs(failure));
        VerifyDisposed(connection, Times.Once());
    }

    [Test, Parallelizable]
    public void ConnectAsync_OpenFails_DisposesConnection() {
        InvalidOperationException failure = new("open failed");
        Mock<DbConnection> connection = CreateUnopenableConnection(failure);
        IDBClient client = ClientFactory.Create(() => connection.Object, new PostgreInfo(), true);

        InvalidOperationException error = Assert.ThrowsAsync<InvalidOperationException>(() => client.Connection.ConnectAsync());

        Assert.That(error, Is.SameAs(failure));
        VerifyDisposed(connection, Times.Once());
    }

    [Test, Parallelizable]
    public void Connect_OpenFailsOnKeptConnection_LeavesConnectionUndisposed() {
        InvalidOperationException failure = new("open failed");
        Mock<DbConnection> connection = CreateUnopenableConnection(failure);
        IDBClient client = ClientFactory.Create(() => connection.Object, new PostgreInfo());

        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => client.Connection.Connect());

        Assert.That(error, Is.SameAs(failure));
        VerifyDisposed(connection, Times.Never());
    }
}

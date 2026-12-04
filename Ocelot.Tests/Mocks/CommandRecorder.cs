using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using Pooshit.Ocelot.Clients;

namespace Pooshit.Ocelot.Tests.Mocks;

/// <summary>Records nonquery commands forwarded to a database client.</summary>
public class CommandRecorder : DispatchProxy {
    /// <summary>Client receiving forwarded calls.</summary>
    public IDBClient Target { get; set; }

    /// <summary>Recorded nonquery command texts.</summary>
    public List<string> Commands { get; } = [];

    /// <inheritdoc />
    protected override object Invoke(MethodInfo method, object[] arguments) {
        if (method.Name.StartsWith("NonQuery"))
            Commands.Add(arguments.OfType<string>().First());
        try {
            return method.Invoke(Target, arguments);
        }
        catch (TargetInvocationException error) when (error.InnerException != null) {
            ExceptionDispatchInfo.Capture(error.InnerException).Throw();
            throw;
        }
    }
}

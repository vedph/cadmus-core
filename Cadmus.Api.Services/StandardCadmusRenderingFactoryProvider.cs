using Cadmus.Export.Config;
using System;
using System.Reflection;

namespace Cadmus.Api.Services;

/// <summary>
/// Standard Cadmus preview factory provider. This is equal to
/// <see cref="StandardRenderingFactoryProvider"/>, and is kept only for
/// compatibility.
/// </summary>
[Obsolete("Use Cadmus.Export.Config.StandardRenderingFactoryProvider")]
public sealed class StandardCadmusRenderingFactoryProvider :
    ICadmusRenderingFactoryProvider
{
    private readonly StandardRenderingFactoryProvider _provider = new();

    /// <summary>
    /// Gets the factory.
    /// </summary>
    /// <param name="profile">The profile.</param>
    /// <param name="additionalAssemblies">The optional additional assemblies.
    /// </param>
    /// <returns>Factory.</returns>
    /// <exception cref="ArgumentNullException">profile</exception>
    public CadmusRenderingFactory GetFactory(string profile,
        params Assembly[] additionalAssemblies) =>
        _provider.GetFactory(profile, additionalAssemblies);
}

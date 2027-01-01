using System;

namespace Cadmus.Export.ML.Renderers;

/// <summary>
/// Options for XML text tree renderers. This is equal to
/// <see cref="Proteus.Rendering.XmlTextTreeRendererOptions"/>, and is kept
/// only for compatibility.
/// </summary>
[Obsolete("Use Proteus.Rendering.XmlTextTreeRendererOptions")]
public class XmlTextTreeRendererOptions :
    Proteus.Rendering.XmlTextTreeRendererOptions
{
}

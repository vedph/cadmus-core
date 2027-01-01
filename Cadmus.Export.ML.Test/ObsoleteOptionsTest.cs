using Cadmus.Export.ML.Renderers;
using Xunit;

namespace Cadmus.Export.ML.Test;

/// <summary>
/// Tests for the obsolete types which must go on working with existing code.
/// </summary>
public sealed class ObsoleteOptionsTest
{
    [Fact]
    public void Configure_ObsoleteOptions_Ok()
    {
#pragma warning disable CS0618 // Type or member is obsolete
        XmlTextTreeRendererOptions options = new()
        {
            RootElement = "tei:body"
        };
#pragma warning restore CS0618

        new TeiOffLinearTextTreeRenderer().Configure(options);
        Assert.NotNull(new TeiAppHelper(options));
    }
}

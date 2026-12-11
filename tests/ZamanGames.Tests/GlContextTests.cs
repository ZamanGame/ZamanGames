using ZamanGames.Application.Emulation.Hosting;

namespace ZamanGames.Tests;

/// <summary>
/// A core that draws through the graphics driver needs a context from the frontend. Creating one
/// must either work or say so, never take the process down: a machine without a driver is normal.
/// </summary>
public sealed class GlContextTests
{
    [Fact]
    public void A_context_is_either_created_or_refused_cleanly()
    {
        using var context = GlContext.TryCreate();

        // A machine with no display and no driver is a normal case: the answer is null and the
        // screen says the core needs a graphics context. Creating one must never throw.
        if (context is null)
        {
            return;
        }

        Assert.NotEqual(IntPtr.Zero, context.GetProcAddress("glGetString"));
    }
}

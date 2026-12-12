using System.Runtime.InteropServices;
using ZamanGames.Application.Emulation;

namespace ZamanGames.Tests;

/// <summary>
/// The environment calls a core makes while it is being set up. Each test drives the real handler
/// with memory laid out the way a core lays it out, because the alternative - trusting the shape
/// from the header - is what crashed Mesen: it sends the extensions as one pipe-separated string
/// where the header declares an array of strings.
/// </summary>
public sealed class LibretroContentInfoTests
{
    [Fact]
    public void ContentInfoAsAnArrayOfStringsIsRead()
    {
        var strings = new[] { Marshal.StringToCoTaskMemUTF8("nes"), Marshal.StringToCoTaskMemUTF8("fds") };
        try
        {
            var array = Marshal.AllocHGlobal(IntPtr.Size * 3);
            try
            {
                Marshal.WriteIntPtr(array, strings[0]);
                Marshal.WriteIntPtr(array, IntPtr.Size, strings[1]);
                Marshal.WriteIntPtr(array, IntPtr.Size * 2, IntPtr.Zero);

                var info = Marshal.AllocHGlobal(16);
                try
                {
                    Marshal.WriteIntPtr(info, array);
                    Marshal.WriteByte(info, IntPtr.Size, 1);
                    Marshal.WriteByte(info, IntPtr.Size + 1, 0);

                    var environment = new LibretroEnvironment("/data", "/saves", "ar");

                    Assert.True(environment.Handle(LibretroEnvironment.SetContentInfoOverride, info));
                    Assert.Equal(new[] { "nes", "fds" }, environment.ContentExtensions);
                    Assert.True(environment.NeedFullPath, "the core asked for a path");
                }
                finally
                {
                    Marshal.FreeHGlobal(info);
                }
            }
            finally
            {
                Marshal.FreeHGlobal(array);
            }
        }
        finally
        {
            foreach (var pointer in strings)
            {
                Marshal.FreeCoTaskMem(pointer);
            }
        }
    }

    [Fact]
    public void ContentInfoAsOnePipeSeparatedStringIsRead()
    {
        // Mesen's shape. Read as an array this is not text, it is an address made of the letters,
        // and following it is the crash this test exists to keep fixed.
        var list = Marshal.StringToCoTaskMemUTF8("nes|fds|unf|unif|nsf");
        try
        {
            var info = Marshal.AllocHGlobal(16);
            try
            {
                Marshal.WriteIntPtr(info, list);
                Marshal.WriteByte(info, IntPtr.Size, 0);
                Marshal.WriteByte(info, IntPtr.Size + 1, 0);

                var environment = new LibretroEnvironment("/data", "/saves", "ar");

                Assert.True(environment.Handle(LibretroEnvironment.SetContentInfoOverride, info));
                Assert.Equal(new[] { "nes", "fds", "unf", "unif", "nsf" }, environment.ContentExtensions);
                Assert.False(environment.NeedFullPath, "the core asked for the bytes");
            }
            finally
            {
                Marshal.FreeHGlobal(info);
            }
        }
        finally
        {
            Marshal.FreeCoTaskMem(list);
        }
    }

    [Fact]
    public void ContentInfoWithNoExtensionsIsAcceptedAndEmpty()
    {
        var info = Marshal.AllocHGlobal(16);
        try
        {
            Marshal.WriteIntPtr(info, IntPtr.Zero);
            Marshal.WriteByte(info, IntPtr.Size, 1);
            Marshal.WriteByte(info, IntPtr.Size + 1, 0);

            var environment = new LibretroEnvironment("/data", "/saves", "ar");

            Assert.True(environment.Handle(LibretroEnvironment.SetContentInfoOverride, info));
            Assert.Empty(environment.ContentExtensions);
            Assert.True(environment.NeedFullPath);
        }
        finally
        {
            Marshal.FreeHGlobal(info);
        }
    }

    [Fact]
    public void ContentInfoIsRefusedRatherThanDereferencedWhenItIsNull()
    {
        var environment = new LibretroEnvironment("/data", "/saves", "ar");

        Assert.False(environment.Handle(LibretroEnvironment.SetContentInfoOverride, IntPtr.Zero));
        Assert.Empty(environment.ContentExtensions);
    }

    [Fact]
    public void ControllerInfoIsAcceptedAndNotReportedAsDeclined()
    {
        var environment = new LibretroEnvironment("/data", "/saves", "ar");
        var info = Marshal.AllocHGlobal(8);
        try
        {
            Assert.True(environment.Handle(LibretroEnvironment.SetControllerInfo, info));
            Assert.DoesNotContain(LibretroEnvironment.SetControllerInfo, environment.DeclinedCommands);
        }
        finally
        {
            Marshal.FreeHGlobal(info);
        }
    }

    [Fact]
    public void InputBitmasksAreAnsweredWithAValueNotOnlyAYea()
    {
        var environment = new LibretroEnvironment("/data", "/saves", "ar");
        var answer = Marshal.AllocHGlobal(4);
        try
        {
            Marshal.WriteByte(answer, 0);

            Assert.True(environment.Handle(LibretroEnvironment.GetInputBitmasks, answer));
            Assert.Equal(1, Marshal.ReadByte(answer));
        }
        finally
        {
            Marshal.FreeHGlobal(answer);
        }
    }

    [Fact]
    public async Task Reading_the_declined_commands_while_the_core_declines_more_does_not_throw()
    {
        // The core declines commands on its own thread while the app reports the list. Enumerating
        // the live set threw "Collection was modified after the enumerator was instantiated" and
        // killed a verification run on Windows.
        var environment = new LibretroEnvironment("/data", "/saves", "ar");
        var reader = Task.Run(() =>
        {
            for (var i = 0; i < 3000; i++)
            {
                _ = environment.DeclinedCommands;
            }
        });

        for (var i = 0; i < 3000; i++)
        {
            environment.Handle(0x8000u + (uint)(i % 7), IntPtr.Zero);
        }

        await reader;
        Assert.NotEmpty(environment.DeclinedCommands);
    }
}

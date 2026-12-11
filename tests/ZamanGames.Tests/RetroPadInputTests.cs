using ZamanGames.Application.Emulation.Input;

namespace ZamanGames.Tests;

public sealed class RetroPadInputTests
{
    [Fact]
    public void The_default_map_binds_the_arrows_to_the_d_pad()
    {
        var map = RetroPadKeyMap.CreateDefault();

        Assert.True(map.TryMap("Up", out var up));
        Assert.True(map.TryMap("Down", out var down));
        Assert.True(map.TryMap("Left", out var left));
        Assert.True(map.TryMap("Right", out var right));

        Assert.Equal(RetroJoypadId.Up, up);
        Assert.Equal(RetroJoypadId.Down, down);
        Assert.Equal(RetroJoypadId.Left, left);
        Assert.Equal(RetroJoypadId.Right, right);
    }

    [Fact]
    public void The_default_map_binds_letters_to_the_four_face_buttons()
    {
        var map = RetroPadKeyMap.CreateDefault();

        Assert.True(map.TryMap("Z", out var b));
        Assert.True(map.TryMap("X", out var a));
        Assert.True(map.TryMap("A", out var y));
        Assert.True(map.TryMap("S", out var x));

        Assert.Equal(RetroJoypadId.B, b);
        Assert.Equal(RetroJoypadId.A, a);
        Assert.Equal(RetroJoypadId.Y, y);
        Assert.Equal(RetroJoypadId.X, x);
    }

    [Fact]
    public void Key_names_are_case_insensitive_and_unknown_keys_are_not_bound()
    {
        var map = RetroPadKeyMap.CreateDefault();

        Assert.True(map.TryMap("enter", out var enter));
        Assert.Equal(RetroJoypadId.Start, enter);
        Assert.False(map.TryMap("F12", out _));
        Assert.False(map.TryMap("", out _));
        Assert.False(map.TryMap(null, out _));
    }

    [Fact]
    public void Pressing_a_key_holds_its_button_and_releasing_clears_it()
    {
        var source = new KeyboardInputSource();

        Assert.True(source.Press("X"));
        Assert.True(source.Poll(0).IsPressed(RetroJoypadId.A));
        Assert.Equal(1, source.Poll(0).Count);

        Assert.True(source.Release("X"));
        Assert.Equal(0, source.Poll(0).Count);
    }

    [Fact]
    public void A_key_with_no_binding_changes_nothing()
    {
        var source = new KeyboardInputSource();

        Assert.False(source.Press("F5"));
        Assert.Equal(RetroPadState.Empty, source.Poll(0));
    }

    [Fact]
    public void Releasing_all_clears_every_port()
    {
        var source = new KeyboardInputSource(portCount: 2);

        source.Press("Up", 0);
        source.Press("Down", 1);
        source.ReleaseAll();

        Assert.Equal(RetroPadState.Empty, source.Poll(0));
        Assert.Equal(RetroPadState.Empty, source.Poll(1));
    }

    [Fact]
    public void Two_keys_on_one_button_share_a_single_bit()
    {
        var map = RetroPadKeyMap.FromPairs(new[]
        {
            new KeyValuePair<string, uint>("X", RetroJoypadId.A),
            new KeyValuePair<string, uint>("Space", RetroJoypadId.A),
        });
        var source = new KeyboardInputSource(map);

        source.Press("X");
        source.Press("Space");
        source.Release("X");

        // Both keys drive the same bit, so the pad only knows one press. This is a real limit of a
        // bitmask and it is stated here so nobody "fixes" it by adding a second bit.
        Assert.False(source.Poll(0).IsPressed(RetroJoypadId.A));
    }

    [Fact]
    public void The_router_answers_a_joypad_button_from_the_last_poll()
    {
        var source = new KeyboardInputSource();
        source.Press("X");
        var router = new LibretroInputRouter(source);

        router.Poll();

        Assert.Equal(1, router.State(0, RetroDevice.Joypad, 0, RetroJoypadId.A));
        Assert.Equal(0, router.State(0, RetroDevice.Joypad, 0, RetroJoypadId.B));
        Assert.Equal(1, router.Polls);
    }

    [Fact]
    public void Every_answer_in_one_frame_comes_from_the_same_snapshot()
    {
        var source = new KeyboardInputSource();
        var router = new LibretroInputRouter(source);

        source.Press("X");
        router.Poll();
        source.Release("X");

        // The press happened before the poll and the release after it: this frame still sees it.
        Assert.Equal(1, router.State(0, RetroDevice.Joypad, 0, RetroJoypadId.A));
        router.Poll();
        Assert.Equal(0, router.State(0, RetroDevice.Joypad, 0, RetroJoypadId.A));
    }

    [Fact]
    public void The_whole_pad_mask_is_answered_when_a_core_asks_for_it()
    {
        var source = new KeyboardInputSource();
        source.Press("Up");
        source.Press("X");
        var router = new LibretroInputRouter(source);

        router.Poll();

        var mask = router.State(0, RetroDevice.Joypad, 0, RetroJoypadId.Mask);
        Assert.Equal((1 << (int)RetroJoypadId.Up) | (1 << (int)RetroJoypadId.A), mask);
    }

    [Fact]
    public void An_unknown_port_an_analog_axis_and_a_button_out_of_range_all_report_nothing()
    {
        var source = new KeyboardInputSource();
        source.Press("X");
        var router = new LibretroInputRouter(source, portCount: 1);

        router.Poll();

        Assert.Equal(0, router.State(1, RetroDevice.Joypad, 0, RetroJoypadId.A));
        Assert.Equal(0, router.State(0, RetroDevice.Analog, 0, 0));
        Assert.Equal(0, router.State(0, RetroDevice.Joypad, 0, 99));
        Assert.Equal(0, router.State(0, 12345, 0, 0));
    }

    [Fact]
    public void A_pad_asked_before_any_poll_reports_nothing_rather_than_the_live_keyboard()
    {
        var source = new KeyboardInputSource();
        source.Press("X");
        var router = new LibretroInputRouter(source);

        Assert.Equal(0, router.State(0, RetroDevice.Joypad, 0, RetroJoypadId.A));
        Assert.Equal(0, router.Polls);
    }

    [Fact]
    public void A_scripted_source_walks_its_frames_and_repeats_the_last_one()
    {
        var frames = new[]
        {
            RetroPadState.Empty.With(RetroJoypadId.Start),
            RetroPadState.Empty,
        };
        var source = new ScriptedInputSource(frames);
        var router = new LibretroInputRouter(source);

        router.Poll();
        Assert.Equal(1, router.State(0, RetroDevice.Joypad, 0, RetroJoypadId.Start));

        router.Poll();
        Assert.Equal(0, router.State(0, RetroDevice.Joypad, 0, RetroJoypadId.Start));

        router.Poll();

        // Two ports are polled per frame, so three frames are six polls of the source.
        Assert.Equal(3, router.Polls);
        Assert.Equal(6, source.Polls);
        Assert.Equal(0, router.State(0, RetroDevice.Joypad, 0, RetroJoypadId.Start));
    }

    [Fact]
    public void A_state_outside_the_sixteen_bits_is_ignored_not_wrapped()
    {
        var state = RetroPadState.Empty.With(RetroJoypadId.R3);

        Assert.Equal(0x8000, state.Bits);
        Assert.Equal(state, state.With(16));
        Assert.Equal(state, state.Without(RetroJoypadId.A));
        Assert.False(state.IsPressed(RetroJoypadId.Mask));
    }
}

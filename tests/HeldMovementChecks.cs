using ChaosSurvivors;

/// <summary>
/// Holding a direction through a Survivors menu must keep the hero moving. Each frame here runs in Relink's order: the
/// input update reads the devices, the stage update consumes that read (or is frozen by the pause), then the render thread
/// opens or closes the menu. A stage update that runs without the direction key is the stop animation.
/// </summary>
internal static unsafe class HeldMovementChecks
{
    private const int W = 0x11, D = 0x20, E = 0x12, Shift = 0x2A, Space = 0x39, Enter = 0x1C, Numpad1 = 0x4F, F4 = 0x3E, RightArrow = 0xCD;
    private const ushort PadA = 0x1000, PadB = 0x2000;

    public static void Run()
    {
        HeldDirectionNeverStops();
        DirectionChangesInsideTheMenuCount();
        OnlySeamlessKeysCarry();
        QueuedMenusStaySeamless();
        MenusOverARunningStageStillBlock();
        ShopExitKeepsMovement();
        PadStickCarries();
        MouseAndJoystick();
        SourceGuards();
        InputBlock.Reset();
    }

    private sealed class Game
    {
        private static readonly Dictionary<int, int> VkOf = new()
        {
            [W] = 0x57, [D] = 0x44, [E] = 0x45, [Shift] = 0x10, [Space] = 0x20, [Enter] = 0x0D, [Numpad1] = 0x61, [F4] = 0x73, [RightArrow] = 0x27
        };

        public readonly HashSet<int> Physical = [];
        public readonly HashSet<int> Seen = [];
        public bool Mouse, Paused, MenuOpen, HandBack;

        public Game()
        {
            InputBlock.Reset();
            InputBlock.NoteStage(false);
            Read();
            Require(!InputBlock.Blocked, "fixture starts unblocked");
        }

        private void Read()
        {
            var keys = new byte[256];
            foreach (var key in Physical) keys[key] = 0x80;
            fixed (byte* p = keys) InputBlock.FilterKeyboard(p);
            Seen.Clear();
            for (int i = 0; i < 256; i++) if (keys[i] != 0) Seen.Add(i);
        }

        /// <summary>One frame. <paramref name="stage"/> is the director's work inside the stage update.</summary>
        public bool Frame(Action? stage = null)
        {
            Read();
            stage?.Invoke();
            InputBlock.NoteStage(Paused);
            bool ran = !Paused;
            Render();
            return ran;
        }

        public void Render()
        {
            InputBlock.PumpReleaseGate(vk => vk == 1 ? Mouse : VkOf.Any(pair => pair.Value == vk && Physical.Contains(pair.Key)));
            InputBlock.SetMenuOpen(MenuOpen, HandBack);
        }

        public void Open() => Frame(() => Paused = MenuOpen = true);
        public void Resume() => Require(Frame(() => Paused = MenuOpen = false), "resume frame must run the stage");
    }

    private static void HeldDirectionNeverStops()
    {
        foreach (var picker in new[] { Numpad1, Enter, Space, F4 })
        {
            var game = new Game();
            game.Physical.Add(D);
            game.Frame();
            game.Open();
            for (int i = 0; i < 90; i++)
            {
                if (i == 80) game.Physical.Add(picker);
                game.Frame();
                Require(game.Seen.SetEquals([D]), $"frame {i} of the menu showed the game [{string.Join(",", game.Seen)}]");
            }
            game.Resume();
            Require(game.Seen.SetEquals([D]), "the first live stage update lost the held direction");
            for (int i = 0; i < 30; i++)
            {
                Require(game.Frame() && game.Seen.SetEquals([D]), "the held direction dropped, or the pick key leaked, after the menu");
                Require(InputBlock.Blocked, "a pick key that is still down must stay withheld");
            }
            game.Physical.Remove(picker);
            game.Frame();
            Require(!InputBlock.Blocked, "holding a direction must not keep the gate up");
            game.Physical.Add(picker);
            game.Frame();
            Require(game.Seen.SetEquals([D, picker]), "a fresh press after the gate must reach the game");
        }

        // A slow render thread closes the menu a few frames after combat resumed.
        var late = new Game();
        late.Physical.Add(D);
        late.Frame();
        late.Open();
        late.Frame();
        late.Frame(() => late.Paused = false);
        for (int i = 0; i < 5; i++)
        {
            Require(late.Seen.SetEquals([D]), "a late render thread stopped the hero");
            late.Frame();
        }
        late.MenuOpen = false;
        late.Frame();
        late.Frame();
        Require(late.Seen.SetEquals([D]) && !InputBlock.Blocked, "late close did not hand input back");
    }

    private static void DirectionChangesInsideTheMenuCount()
    {
        var game = new Game();
        game.Physical.Add(D);
        game.Frame();
        game.Open();
        game.Frame();
        game.Physical.Remove(D);
        game.Frame();
        Require(game.Seen.Count == 0, "a direction released in the menu must be released for the game");
        game.Physical.Add(W);
        game.Frame();
        game.Resume();
        Require(game.Seen.SetEquals([W]), "a direction pressed in the menu must work from the first live frame");
    }

    private static void OnlySeamlessKeysCarry()
    {
        var game = new Game();
        game.Physical.UnionWith([D, Shift, Space]);
        game.Frame();
        game.Open();
        game.Frame();
        Require(game.Seen.SetEquals([D, Shift, Space]), "keys held since before the menu must not be released");
        game.Physical.Remove(Space);
        game.Frame();
        game.Physical.UnionWith([Space, E]);
        game.Frame();
        Require(game.Seen.SetEquals([D, Shift]), "keys pressed in the menu belong to the menu");
        game.Resume();
        game.Frame();
        Require(game.Seen.SetEquals([D, Shift]), "Space confirmed a card, so it must not become a jump");
        game.Physical.Remove(Space);
        game.Physical.Remove(E);
        game.Frame();
        game.Frame();
        Require(!InputBlock.Blocked && game.Seen.SetEquals([D, Shift]), "gate must lift once the menu keys are up");
    }

    private static void QueuedMenusStaySeamless()
    {
        var game = new Game();
        game.Physical.Add(D);
        game.Frame();
        var held = new HashSet<int> { D };
        for (int menu = 0; menu < 4; menu++)
        {
            game.Open();
            game.Physical.Add(Numpad1);
            game.Frame();
            Require(game.Seen.SetEquals(held), "queued menu lost a held key");
            game.Resume();
            Require(game.Seen.SetEquals(held), "held key lost between queued menus");
            if (menu == 1) // pressed in the gap, so the game sees it and it must carry through the later menus
            {
                game.Physical.Add(Shift);
                held.Add(Shift);
            }
            game.Frame();
            Require(game.Seen.SetEquals(held), "key pressed between two menus was dropped");
            if (menu % 2 == 0) game.Physical.Remove(Numpad1);
        }
    }

    private static void MenusOverARunningStageStillBlock()
    {
        var game = new Game();
        game.Physical.UnionWith([D, Shift]);
        game.Frame();
        game.Frame(() => game.MenuOpen = true);
        game.Physical.Add(Enter);
        for (int i = 0; i < 5; i++)
        {
            game.Frame();
            Require(game.Seen.Count == 0, "a menu over a running stage must withhold everything");
        }
        game.MenuOpen = false;
        game.Render();
        game.Frame();
        Require(game.Seen.Contains(D) && !game.Seen.Contains(Enter), "movement must return as soon as the menu closes");

        // Carrying ends when a menu stays up over combat that has resumed.
        var stuck = new Game();
        stuck.Physical.Add(D);
        stuck.Frame();
        stuck.Open();
        stuck.Frame(() => stuck.Paused = false);
        for (int i = 0; i <= InputBlock.CarryStageTicks; i++) stuck.Frame();
        Require(InputBlock.Blocked && stuck.Seen.Count == 0, "a menu that outlives its pause must block again");
    }

    private static void ShopExitKeepsMovement()
    {
        var game = new Game();
        game.Physical.Add(W);
        game.Frame();
        game.Open();
        game.Physical.Add(Enter);
        game.Frame();
        game.HandBack = true; // the shop is gone, Enter is still down
        game.Frame(() => game.Paused = false);
        for (int i = 0; i < 3 * InputBlock.CarryStageTicks; i++)
        {
            game.Frame();
            Require(game.Seen.SetEquals([W]), "waiting for the shop's closing key must not stop the hero");
        }
        game.Physical.Remove(Enter);
        game.MenuOpen = game.HandBack = false;
        game.Frame();
        game.Frame();
        Require(!InputBlock.Blocked && game.Seen.SetEquals([W]), "shop exit must hand input back");
    }

    private static (ushort Buttons, byte Lt, byte Rt, short Lx, short Ly, short Rx, short Ry, uint Packet) Pad(
        ushort buttons, byte rt = 0, short lx = 0, short rx = 0)
    {
        var state = new byte[16];
        BitConverter.TryWriteBytes(state.AsSpan(0), 7u);
        BitConverter.TryWriteBytes(state.AsSpan(4), buttons);
        state[7] = rt;
        BitConverter.TryWriteBytes(state.AsSpan(8), lx);
        BitConverter.TryWriteBytes(state.AsSpan(12), rx);
        fixed (byte* p = state) InputBlock.FilterPad(0, p);
        return (BitConverter.ToUInt16(state, 4), state[6], state[7], BitConverter.ToInt16(state, 8), BitConverter.ToInt16(state, 10),
            BitConverter.ToInt16(state, 12), BitConverter.ToInt16(state, 14), BitConverter.ToUInt32(state, 0));
    }

    private static void PadStickCarries()
    {
        _ = new Game();
        var open = Pad(PadB, rt: 200, lx: 30000, rx: 9000);
        Require(open == (PadB, 0, 200, 30000, 0, 9000, 0, 7u), "an unblocked pad must be untouched");
        InputBlock.NoteStage(true);
        InputBlock.SetMenuOpen(true);
        var menu = Pad((ushort)(PadB | PadA), rt: 200, lx: 30000, rx: 9000);
        Require(menu.Lx == 30000 && menu.Rx == 0 && menu.Buttons == PadB && menu.Rt == 200, "paused menu must pass the left stick and held controls only");
        InputBlock.NoteStage(false);
        InputBlock.SetMenuOpen(false);
        Require(Pad((ushort)(PadB | PadA), rt: 200, lx: 30000) is { Lx: 30000, Buttons: PadB, Rt: 200 }, "the pick button leaked before the gate snapshot");
        InputBlock.PumpReleaseGate(static _ => false, static () => PadB | PadA);
        Require(InputBlock.Blocked, "the pick button must hold the gate");
        Require(Pad((ushort)(PadB | PadA), rt: 200, lx: 30000, rx: 9000) is { Lx: 30000, Rx: 9000, Buttons: PadB, Rt: 200 }, "gate must withhold only the pick button");
        InputBlock.PumpReleaseGate(static _ => false, static () => PadB);
        Require(!InputBlock.Blocked, "a held-through button must not extend the gate");

        InputBlock.NoteStage(false);
        InputBlock.SetMenuOpen(true); // town: the stage keeps running
        InputBlock.NoteStage(false);
        Require(Pad(PadB, rt: 200, lx: 30000, rx: 9000) is { Lx: 0, Rx: 0, Buttons: 0, Rt: 0 }, "a menu over a running stage must read a neutral pad");
        InputBlock.Reset();
    }

    private static void MouseAndJoystick()
    {
        static bool MousePasses()
        {
            var state = new byte[20];
            state[0] = 5; state[12] = 0x80;
            fixed (byte* p = state) InputBlock.NeutralizeDeviceState(1, (nint)p, state.Length);
            Require(state[0] == 0 == (state[12] == 0), "mouse must be withheld as a whole");
            return state[0] != 0;
        }
        static (int X, int Z, byte Button) Joystick(int x, int z, byte button)
        {
            var state = new byte[80];
            BitConverter.TryWriteBytes(state.AsSpan(0), x);
            BitConverter.TryWriteBytes(state.AsSpan(8), z);
            state[48] = button;
            fixed (byte* p = state) InputBlock.NeutralizeDeviceState(2, (nint)p, state.Length);
            return (BitConverter.ToInt32(state, 0), BitConverter.ToInt32(state, 8), state[48]);
        }

        foreach (bool click in new[] { true, false })
        {
            var game = new Game();
            game.Physical.Add(D);
            game.Frame();
            game.Open();
            Require(!MousePasses(), "menu must withhold the mouse");
            Require(Joystick(500, 100, 0) == (500, 100, 0), "joystick snapshot");
            Require(Joystick(900, 700, 0x80) == (900, 100, 0), "a paused menu must pass only the left stick of a DirectInput pad");
            game.Mouse = click;
            if (!click) game.Physical.Add(Numpad1);
            game.Resume();
            game.Frame();
            Require(InputBlock.Blocked && game.Seen.SetEquals([D]), "gate must be up with only the direction showing");
            Require(MousePasses() == !click, "the mouse may only wait for its own click");
            Require(Joystick(900, 700, 0) == (900, 700, 0), "no pad button closed the menu, so a DirectInput pad must be live");
        }
    }

    private static void SourceGuards()
    {
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../.."));
        string bridge = File.ReadAllText(Path.Combine(root, "Native", "NativeBridge.cs"));
        int note = bridge.IndexOf("InputBlock.NoteStage(freeze);", StringComparison.Ordinal);
        int run = bridge.IndexOf("if (!freeze) _stageHook!.OriginalFunction(stage);", StringComparison.Ordinal);
        Require(note >= 0 && run > note, "the stage hook must report the freeze before the stage update runs");
        string overlay = File.ReadAllText(Path.Combine(root, "Ui", "SurvivorOverlay.cs"));
        Require(overlay.Contains("hasRolanShop: true) & ~ShopBrowse", StringComparison.Ordinal),
            "W and S must not hold the shop exit quarantine");
    }

    private static void Require(bool ok, string message)
    {
        if (!ok) throw new InvalidOperationException(message);
    }
}

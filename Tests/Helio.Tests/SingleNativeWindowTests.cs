using System.Numerics;
using Helio.Controls;
using Helio.Core;
using Helio.Rendering;
using static SDL2.SDL;

namespace Helio.Tests;

/// <summary>
/// Android's way of showing several windows, run on SDL's headless driver
/// </summary>
public class SingleNativeWindowTests
{
    [Fact]
    public void WindowsShareTheNativeOne_AndBackClosesTheTopFirst()
    {
        SdlLibraries.Register();
        SDL_SetHint("SDL_VIDEODRIVER", "dummy");
        SDL_SetHint("SDL_RENDER_DRIVER", "software");

        var runtime = new HelioRuntime { SingleNativeWindow = true };
        void Do(Action action)
        {
            var done = new TaskCompletionSource();
            runtime.Invoke(() =>
            {
                try { action(); done.SetResult(); }
                catch (Exception e) { done.SetException(e); }
            });
            Assert.True(Task.WhenAny(done.Task, Task.Delay(10_000)).Result == done.Task, "the runtime didn't answer");
            done.Task.GetAwaiter().GetResult();
        }

        var main = new Window { Size = new(800, 600) };
        int below = 0, clicks = 0;
        var covered = new Button { Size = new(800, 600) };
        covered.Click += (_, _) => below++;
        main.Add(covered);

        var dialog = new Window { Size = new(200, 100) };
        var button = new Button { Position = new(10, 10), Size = new(50, 30) };
        button.Click += (_, _) => clicks++;
        dialog.Add(button);
        bool refuse = true;
        dialog.Closing += (_, e) => e.Cancel = refuse;

        void Click(int x, int y) => Do(() =>
        {
            uint id = Enumerable.Range(1, 100).Select(i => (uint)i).First(i => SDL_GetWindowFromID(i) != 0);
            foreach (var type in new[] { SDL_EventType.SDL_MOUSEBUTTONDOWN, SDL_EventType.SDL_MOUSEBUTTONUP })
            {
                var evt = new SDL_Event { type = type };
                evt.button = new SDL_MouseButtonEvent { type = type, windowID = id, button = (byte)SDL_BUTTON_LEFT, x = x, y = y };
                SDL_PushEvent(ref evt);
            }
        });

        // SDL rewrites finger coordinates when the renderer has a viewport, which a dialog must not depend on
        void Tap(int x, int y) => Do(() =>
        {
            uint id = Enumerable.Range(1, 100).Select(i => (uint)i).First(i => SDL_GetWindowFromID(i) != 0);
            foreach (var type in new[] { SDL_EventType.SDL_FINGERDOWN, SDL_EventType.SDL_FINGERUP })
            {
                var evt = new SDL_Event { type = type };
                evt.tfinger = new SDL_TouchFingerEvent { type = (uint)type, x = x / 800f, y = y / 600f };
                // windowID, which SDL2-CS lacks
                unsafe { *(uint*)((byte*)&evt + 44) = id; }
                SDL_PushEvent(ref evt);
            }
        });

        runtime.Open(main);
        runtime.Start();
        try
        {
            Do(() => main.ShowModal(dialog));
            Do(() => Assert.Equal(new Vector2(200, 100), dialog.Size));
            // the dialog is centered at (300, 250)
            Click(320, 270);
            Click(20, 20);
            Do(() => Assert.Equal((1, 0), (clicks, below)));
            Tap(320, 270);
            Tap(20, 20);
            Do(() => Assert.Equal((2, 0), (clicks, below)));

            // a lost graphics device gets a new renderer, and drawing goes on with it
            uint Pixel()
            {
                uint id = Enumerable.Range(1, 100).Select(i => (uint)i).First(i => SDL_GetWindowFromID(i) != 0);
                var rect = new SDL_Rect { x = 315, y = 265, w = 1, h = 1 };
                uint pixel = 0;
                unsafe { Assert.Equal(0, SDL_RenderReadPixels(SDL_GetRenderer(SDL_GetWindowFromID(id)), ref rect, SDL_PIXELFORMAT_ARGB8888, (nint)(&pixel), 4)); }
                return pixel;
            }

            Do(() => button.BackgroundColor = System.Drawing.Color.Red);
            Do(() => { });
            Do(() => Assert.Equal(0xFFFF0000, Pixel()));
            Do(() =>
            {
                button.BackgroundColor = System.Drawing.Color.Blue;
                var reset = new SDL_Event { type = (SDL_EventType)0x2001 };
                SDL_PushEvent(ref reset);
            });
            Do(() => { });
            Do(() => Assert.Equal(0xFF0000FF, Pixel()));

            // a normal window fills the screen, over the dialog
            var page = new Window { Size = new(300, 300) };
            Do(() => dialog.ShowWindow(page));
            Do(() => Assert.Equal(new Vector2(800, 600), page.Size));
            runtime.GoBack();
            Do(() => Assert.Null(page.Host));

            // Back closes a popup before the window, and Closing can refuse
            Do(() => dialog.ShowPopup(new Panel { Size = new(10, 10) }, Vector2.Zero));
            runtime.GoBack();
            Do(() => Assert.False(dialog.HasPopups));
            runtime.GoBack();
            Do(() => Assert.NotNull(dialog.Host));
            refuse = false;
            runtime.GoBack();
            Do(() => Assert.Null(dialog.Host));

            Click(20, 20);
            Do(() => Assert.Equal(1, below));

            // system bars: the window keeps out of them
            runtime.SetSafeInsets(10, 40, 30, 20);
            Do(() => Assert.Equal(new Vector2(760, 540), main.Size));
            Click(20, 30);
            Do(() => Assert.Equal(1, below));
            Click(20, 50);
            Do(() => Assert.Equal(2, below));
        }
        finally
        {
            refuse = false;
            runtime.GoBack();
            runtime.Stop();
            runtime.Join();
        }

        Assert.Null(main.Host);
    }
}

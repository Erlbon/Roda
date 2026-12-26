// Roda addition (25 Dec 2026, 4261A, Show me where). Licensed under the Apache License 2.0, like the rest of this tree.
// The guides, and what is in them that needs no window. GuideOverlay shows them.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.ActionCentre
{
    /// <summary>One step: what the card says, and the names of the elements the ring goes round (the first one on screen). No other element in Roda may have the name.</summary>
    public sealed record GuideStep(string Text, params string[] Names);

    /// <summary>
    /// How to do one thing with Roda's own buttons. A step names its element by the Name it has in the code, so the ring finds it
    /// wherever it stands now: on the rail, on any screen's menu bar, or in what the step before it opened.
    /// </summary>
    public sealed record Guide(string Title, string Words, string Missing, params GuideStep[] Steps)
    {
        public static readonly IReadOnlyList<Guide> All = new[]
        {
            new Guide("Turn the sound up or down", "volume audio speaker louder quieter mute lyd volum lyden demp",
                "The speaker cannot be clicked now. It may be hidden or switched off, or this PC has no sound device.",
                new GuideStep("Click the speaker.", "SoundButton"),
                new GuideStep("Drag the needle to the right for louder, to the left for quieter. A click on the speaker beside it turns the sound off and on.", "SoundLevel")),
            new Guide("Join a Wi-Fi network", "wifi wireless internet connect nettverk nett",
                "The network icon is not on the screen now. It may be hidden or switched off.",
                new GuideStep("Click the network icon. It is a Wi-Fi fan, or a plug while a cable is in.", "NetworkMenuItem"),
                new GuideStep("Click your network. If it asks for the key, type it and click Connect.", "lstNetworks", "wifiMessage")),
            new Guide("Take a picture of the screen", "screenshot grab snip capture crop skjermbilde skjermdump utklipp",
                "The camera is not on the screen now. It may be hidden, or the screen grabber is switched off.",
                new GuideStep("Click the camera.", "CameraMenuItem"),
                new GuideStep("Click Crop an area, then drag over what you want in the picture. This guide closes as you click, so it is not in the picture.", "CropItem")),
            new Guide("Turn off or restart the PC", "shut down shutdown power reboot avslutt omstart",
                "The power button is not on the screen now. It is on the status panel, which may be switched off.",
                new GuideStep("Click the power button.", "RailPower"),
                new GuideStep("Click Shut down to turn the PC off, or Restart. Roda asks before it does either.", "PowerMenu")),
            new Guide("Start a program", "start menu app apps open launch find startmeny programmer",
                "The Programs menu is not on the screen now. It may be hidden or switched off.",
                new GuideStep("Click the Programs menu.", "ProgramsMenu"),
                new GuideStep("Type the first letters of the program's name, then click it in the list.", "ProgramSearch")),
        };

        private const int ShortestText = 3;   // "s" alone would list most of them

        /// <summary>The guides where every typed word starts a word of the title, in English or as shown, or of the extra words.</summary>
        public static List<Guide> Match(string text) => text.Length < ShortestText ? new List<Guide>()
            : All.Where(g => NameMatch.EachWordStartsAWord($"{g.Title} {DisplayString.Translate(g.Title)} {g.Words}",
                                                           text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries))).ToList();
    }

    /// <summary>Which step a guide is on, and which step's element the ring is round.</summary>
    public sealed class GuideRun
    {
        private readonly int _steps;
        private bool _nextWasThere = true;

        public GuideRun(int steps) => _steps = steps;

        public int Step { get; private set; }

        /// <summary>The step whose element has the ring: this one's, or the one that opens it while it is not on screen; null when none is.</summary>
        public int? Ringed { get; private set; }

        /// <summary>Back (-1) or Next (1).</summary>
        public void Go(int by)
        {
            Step = Math.Clamp(Step + by, 0, _steps - 1);
            _nextWasThere = true;
        }

        /// <summary>Looks at what is on screen now. The next step's element coming up means the person did this step.</summary>
        public void Look(Func<int, bool> isThere)
        {
            bool nextIsThere = Step + 1 < _steps && isThere(Step + 1);
            if (nextIsThere && !_nextWasThere)
            {
                Step++;
                nextIsThere = Step + 1 < _steps && isThere(Step + 1);
            }
            _nextWasThere = nextIsThere;
            Ringed = Enumerable.Range(0, Step + 1).Reverse().Where(isThere).Cast<int?>().FirstOrDefault();
        }
    }

    public static class GuidePlace
    {
        /// <summary>Where the card goes, in device pixels: beside <paramref name="keepFree"/> and never over it while there is room on
        /// the screen. Beside a tall thing (the rail, an open menu) it stands left or right, by a wide one (a bar) under or over.</summary>
        public static Rectangle Card(Rectangle screen, Rectangle keepFree, Rectangle ring, Size card, bool tall, int gap)
        {
            int x = Math.Clamp(ring.Left + (ring.Width - card.Width) / 2, screen.Left + gap, Math.Max(screen.Left + gap, screen.Right - card.Width - gap));
            int y = Math.Clamp(ring.Top, screen.Top + gap, Math.Max(screen.Top + gap, screen.Bottom - card.Height - gap));
            var beside = new[] { new Point(keepFree.Left - gap - card.Width, y), new Point(keepFree.Right + gap, y) };
            var along = new[] { new Point(x, keepFree.Bottom + gap), new Point(x, keepFree.Top - gap - card.Height) };
            foreach (Point at in tall ? beside.Concat(along) : along.Concat(beside))
                if (screen.Contains(new Rectangle(at, card))) return new Rectangle(at, card);
            return new Rectangle(new Point(screen.Left + gap, screen.Bottom - card.Height - gap), card);
        }
    }
}

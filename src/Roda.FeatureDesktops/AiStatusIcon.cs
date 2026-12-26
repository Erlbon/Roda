// Roda addition (new file, 26 Dec 2026; the owner's pick "the thin lines" of three sets). Licensed under the Apache License 2.0.
// One icon for each status of an AI job or session, the same in the Jobs list and on the AI room's bar. Each has a shape of
// its own, so they are told apart without the colour: diamond with a mark, double chevron, tick, cross, hourglass, box with
// cut corners. Flat: a status cannot be pressed. The colours are the theme's own keys.

#if !RODAPE
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Roda.Ai;

namespace Roda.FeatureDesktops
{
    public enum AiStatus { WaitingForYou, Working, Done, Failed, Queued, Stopped }

    public static class AiStatusIcon
    {
        /// <summary>The drawing on a square of 16 by 16, and the theme key of its colour.</summary>
        public static readonly IReadOnlyDictionary<AiStatus, (string Lines, string Colour, string Name)> Icons = new Dictionary<AiStatus, (string, string, string)>
        {
            [AiStatus.WaitingForYou] = ("M8,0.9 L15.1,8 L8,15.1 L0.9,8 Z M8,4.2 V9 M8,10.4 V11.9", "RodaAlertYellow", "Waiting for you"),
            [AiStatus.Working] = ("M2.5,2.5 L8,8 L2.5,13.5 M8,2.5 L13.5,8 L8,13.5", "RodaBarAmber", "Working"),
            [AiStatus.Done] = ("M1.6,8.4 L6,12.8 L14.4,3.4", "RodaAlertGreen", "Done"),
            [AiStatus.Failed] = ("M2.8,2.8 L13.2,13.2 M13.2,2.8 L2.8,13.2", "RodaAlertRed", "Failed"),
            [AiStatus.Queued] = ("M2.6,1.3 H13.4 M2.6,14.7 H13.4 M4,1.3 V4 L8,8 L12,4 V1.3 M4,14.7 V12 L8,8 L12,12 V14.7", "RodaBarMuted", "Queued"),
            [AiStatus.Stopped] = ("M4,2 H12 L14,4 V12 L12,14 H4 L2,12 V4 Z", "RodaBarMuted", "Stopped"),
        };

        public static AiStatus Of(AiState s) => s switch
        {
            AiState.Waiting => AiStatus.WaitingForYou,
            AiState.Working => AiStatus.Working,
            AiState.Done => AiStatus.Done,
            _ => AiStatus.Stopped,
        };

        public static AiStatus Of(JobEntry j) => j.State switch
        {
            JobState.Waiting => AiStatus.WaitingForYou,
            JobState.Queued => AiStatus.Queued,
            JobState.Running => j.WaitingForSite != null ? AiStatus.WaitingForYou : AiStatus.Working,
            JobState.Done => AiStatus.Done,
            JobState.Cancelled => AiStatus.Stopped,
            _ => AiStatus.Failed,   // failed, or lost its program
        };

        /// <summary>The icon at a size. Below 14 the line is a little stronger, or it fades at that size.</summary>
        public static FrameworkElement Draw(AiStatus status, double size)
        {
            var (lines, colour, name) = Icons[status];
            var path = new Path { Width = 16, Height = 16, Data = Geometry.Parse(lines), StrokeThickness = size < 14 ? 2 : 1.4, StrokeLineJoin = PenLineJoin.Miter };
            path.SetResourceReference(Shape.StrokeProperty, colour);
            return new Viewbox { Width = size, Height = size, Child = path, ToolTip = name };
        }
    }
}
#endif

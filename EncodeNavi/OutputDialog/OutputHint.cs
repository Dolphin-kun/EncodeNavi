using EncodeNavi.Analysis;
using EncodeNavi.Recommendation;
using EncodeNavi.Settings;
using YukkuriMovieMaker.Commons;

namespace EncodeNavi.OutputDialog
{
    internal enum OutputHintKind
    {
        Warning,
        Ok,
        Info,
    }

    internal record OutputHint(string Target, OutputHintKind Kind, string Text, string? ToolTip = null, string? CopyText = null);

    internal static class OutputHintBuilder
    {
        public static IReadOnlyList<OutputHint> Build()
        {
            if (OutputMethodDetector.GetSelectedOrNull() is not { } method)
                return [];

            var settings = EncodeNaviSettings.Default;
            if (AnalysisStore.Result is not { } analysis || AnalysisStore.Project is not { } project)
            {
                var text = AnalysisStore.IsAnalyzing
                    ? string.Format(Texts.HintStatusFormat, AnalysisStore.StatusText)
                    : Texts.HintNotAnalyzed;
                return [new(OutputSettingTargets.General, OutputHintKind.Info, text)];
            }

            var plan = Recommender.Recommend(settings.Goal, settings.Platform, settings.CustomGoal, method, project, analysis, CurrentOutputSettings.Read(method));
            var misconfigured = plan.Items.Where(x => x.IsMisconfigured && x.Target != null).ToList();
            var goalName = EnumEx.GetDisplayName(settings.Goal);
            var analyzingText = AnalysisStore.IsAnalyzing ? Texts.HintReanalyzing : "";

            if (misconfigured.Count == 0)
                return [new(OutputSettingTargets.General, OutputHintKind.Ok, string.Format(Texts.HintOkFormat, goalName, analyzingText))];

            var hints = new List<OutputHint>();
            foreach (var group in misconfigured.GroupBy(x => x.Target!))
            {
                var toolTip = string.Join("\n\n", group.Select(x => $"{x.Name}: {x.Current} → {x.Value}\n{x.Reason}"));
                var hint = group.Key switch
                {
                    OutputSettingTargets.VideoOptions => new OutputHint(group.Key, OutputHintKind.Warning, Texts.HintUseVideoOptions, toolTip, CommandText.ForPaste(plan.VideoOptions)),
                    OutputSettingTargets.AudioOptions => new OutputHint(group.Key, OutputHintKind.Warning, Texts.HintUseAudioOptions, toolTip, CommandText.ForPaste(plan.AudioOptions)),
                    OutputSettingTargets.General => null,
                    _ => new OutputHint(group.Key, OutputHintKind.Warning, string.Format(Texts.HintRecommendedFormat, string.Join(" / ", group.Select(x => x.Value))), toolTip),
                };
                if (hint != null)
                    hints.Add(hint);
            }

            var general = misconfigured.Where(x => x.Target == OutputSettingTargets.General).ToList();
            var generalText = string.Format(Texts.HintMisconfiguredFormat, misconfigured.Count, goalName, analyzingText)
                + string.Concat(general.Select(x => $" / {x.Name}: {x.Value}{x.ChangeHint}"));
            var generalToolTip = string.Join("\n", misconfigured.Select(x => string.Format(Texts.HintMisconfiguredItemFormat, x.Name, x.Current, x.Value)));
            hints.Add(new(OutputSettingTargets.General, OutputHintKind.Warning, generalText, generalToolTip));

            return hints;
        }
    }
}

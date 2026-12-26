// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using osu.Game.Scoring;

namespace PerformanceCalculatorGUI.Screens.MyCollections
{
    public enum PpTarget
    {
        Master,
        Branch
    }

    public class CollectionScore : ScoreInfo
    {
        // Not used for now, everything is based of normal "PP" member
        public double MasterPP = 0;
        public double BranchPP = 0;

        // Used in delta mode for calculating expected deltas
        public double DeltaPercentage = 1;

        internal CollectionScore()
        {
        }

        public CollectionScore(ScoreInfo score)
        {
            ID = score.ID;
            BeatmapInfo = score.BeatmapInfo;
            BeatmapHash = score.BeatmapHash;
            Ruleset = score.Ruleset;
            ClientVersion = score.ClientVersion;
            Hash = score.Hash;
            DeletePending = score.DeletePending;
            TotalScore = score.TotalScore;
            TotalScoreWithoutMods = score.TotalScoreWithoutMods;
            TotalScoreVersion = score.TotalScoreVersion;
            LegacyTotalScore = score.LegacyTotalScore;
            BackgroundReprocessingFailed = score.BackgroundReprocessingFailed;
            MaxCombo = score.MaxCombo;
            Combo = score.Combo;
            Accuracy = score.Accuracy;
            PP = score.PP;
            Rank = score.Rank;
            Passed = score.Passed;
            Ranked = score.Ranked;
            Position = score.Position;
            Date = score.Date;
            OnlineID = score.OnlineID;
            LegacyOnlineID = score.LegacyOnlineID;
            HasOnlineReplay = score.HasOnlineReplay;
            IsLegacyScore = score.IsLegacyScore;
            User = score.User;
            ModsJson = score.ModsJson;
            StatisticsJson = score.StatisticsJson;
            MaximumStatisticsJson = score.MaximumStatisticsJson;
            Statistics = score.Statistics;
            MaximumStatistics = score.MaximumStatistics;
            HitEvents = score.HitEvents;
            HealthGraph = score.HealthGraph;

            foreach (var pause in score.Pauses)
                Pauses.Add(pause);

            foreach (var file in score.Files)
                Files.Add(file);
        }

        public CollectionScore(ScoreInfo score, PpTarget target) : this(score)
        {
            if (target == PpTarget.Master) MasterPP = score.PP ?? -1;
            else if (target == PpTarget.Branch) BranchPP = score.PP ?? -1;
        }
    }
}

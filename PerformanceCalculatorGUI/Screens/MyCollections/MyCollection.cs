// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using osu.Framework.Bindables;
using PerformanceCalculatorGUI.Configuration;

namespace PerformanceCalculatorGUI.Screens.MyCollections
{
    public class MyCollection
    {
        [JsonIgnore]
        internal string? SavedPath { get; set; }

        [JsonProperty("version")]
        public int Version { get; set; }

        [JsonProperty("name")]
        public Bindable<string> Name { get; protected set; } = new Bindable<string>();

        [JsonProperty("cover_beatmapset_id")]
        public Bindable<string> CoverBeatmapSetId { get; protected set; } = new Bindable<string>();

        [JsonProperty("ruleset_id")]
        public int RulesetId { get; set; }

        [JsonProperty("scores", Order = 1)]
        public List<string> EncodedScores { get; protected set; } = [];

        [JsonIgnore]
        public BindableList<CollectionScore> Scores => scores.Value;

        [JsonIgnore]
        public int ScoreCount => scores.IsValueCreated ? Scores.Count : EncodedScores.Count;

        private readonly Lazy<BindableList<CollectionScore>> scores;

        public MyCollection()
        {
            scores = new Lazy<BindableList<CollectionScore>>(decodeScores);
        }

        public MyCollection(string name, int coverBeatmapSetId, int rulesetId) : this()
        {
            Name.Value = name;
            CoverBeatmapSetId.Value = coverBeatmapSetId.ToString();
            RulesetId = rulesetId;
        }

        public void EncodeScores()
        {
            if (!scores.IsValueCreated)
                return;

            var encoded = new List<string>(Scores.Count);
            foreach (var score in Scores)
                encoded.Add(encodeScore(score));

            EncodedScores = encoded;
            Version = ScoreInfoCacheManager.VERSION;
        }

        private BindableList<CollectionScore> decodeScores()
        {
            var result = new BindableList<CollectionScore>();
            foreach (string score in EncodedScores)
                result.Add(decodeScore(score, Version));

            return result;
        }

        private static string encodeScore(CollectionScore score)
        {
            using (var memoryStream = new MemoryStream())
            using (var writer = new BinaryWriter(memoryStream))
            {
                ScoreInfoCacheManager.WriteScore(writer, score);

                writer.Write(score.MasterPP);
                writer.Write(score.BranchPP);
                writer.Write(score.DeltaPercentage);

                return Convert.ToBase64String(memoryStream.ToArray()); // Convert to string
            }
        }

        private static CollectionScore decodeScore(string data, int version)
        {
            byte[] byteArray = Convert.FromBase64String(data); // Convert string back to bytes
            using (var memoryStream = new MemoryStream(byteArray))
            using (var reader = new BinaryReader(memoryStream))
            {
                var collectionScore = new CollectionScore();
                ScoreInfoCacheManager.ReadScore(reader, version, collectionScore);
                if (version < 1) return collectionScore;

                collectionScore.MasterPP = reader.ReadDouble();
                collectionScore.BranchPP = reader.ReadDouble();
                collectionScore.DeltaPercentage = reader.ReadDouble();

                return collectionScore;
            }
        }
    }
}

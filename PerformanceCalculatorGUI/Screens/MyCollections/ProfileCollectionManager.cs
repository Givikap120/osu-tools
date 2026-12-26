// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.IO;
using Newtonsoft.Json;
using osu.Framework.Bindables;

namespace PerformanceCalculatorGUI.Screens.MyCollections
{
    public class ProfileCollectionManager : CollectionManager<ProfileCollection>
    {
        protected override string CollectionsDirectory => "collections_profile";
        protected override string CollectionsFilePathOld => "collection_profiles.json";

        protected override string GetPath(MyCollection collection) =>
            collection.SavedPath ?? Path.Combine(CollectionsDirectory, collection.RulesetId.ToString(), FileName(collection.Name.Value));

        protected override bool AlreadySaved(ProfileCollection collection)
        {
            string legacy = base.GetPath(collection);
            return File.Exists(GetPath(collection)) ||
                   (File.Exists(legacy) && matches(legacy, collection.Name.Value, collection.RulesetId));
        }

        public ProfileCollection? Find(string username, int rulesetId)
        {
            MigrateOldCollections();

            string filename = FileName(username.ToLowerInvariant());
            string directory = Path.Combine(CollectionsDirectory, rulesetId.ToString());

            string[] folders = { directory, CollectionsDirectory };

            // Older versions saved all rulesets in the same directory.
            foreach (string folder in folders)
            {
                string path = Path.Combine(folder, filename);
                if (File.Exists(path) && matches(path, username, rulesetId))
                    return ReadCollection(path);
            }

            // IDs and previous usernames aren't part of the filename.
            foreach (string folder in folders)
            {
                if (!Directory.Exists(folder))
                    continue;

                foreach (string path in Directory.EnumerateFiles(folder, "*.json"))
                {
                    if (Path.GetFileName(path) != filename && matches(path, username, rulesetId))
                        return ReadCollection(path);
                }
            }

            return null;
        }

        private static bool matches(string path, string username, int rulesetId)
        {
            using var stream = File.OpenText(path);
            using var reader = new JsonTextReader(stream);
            var serializer = JsonSerializer.CreateDefault();
            bool playerMatches = false;
            bool rulesetMatches = false;

            while (reader.Read())
            {
                if (reader.TokenType != JsonToken.PropertyName || reader.Depth != 1)
                    continue;

                switch ((string)reader.Value!)
                {
                    case "player":
                        reader.Read();
                        var player = serializer.Deserialize<Bindable<RecalculationPlayer>>(reader);
                        if (player?.Value?.IsThisUsername(username) != true)
                            return false;

                        playerMatches = true;
                        break;

                    case "ruleset_id":
                        if (reader.ReadAsInt32() != rulesetId)
                            return false;

                        rulesetMatches = true;
                        break;

                    default:
                        reader.Skip();
                        break;
                }

                if (playerMatches && rulesetMatches)
                    return true;
            }

            return false;
        }
    }
}

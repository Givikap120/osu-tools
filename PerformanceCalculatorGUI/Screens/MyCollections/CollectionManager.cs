// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using osu.Game.Extensions;

namespace PerformanceCalculatorGUI.Screens.MyCollections
{
    public abstract class CollectionManager
    {
        protected abstract string CollectionsDirectory { get; }
        protected abstract string CollectionsFilePathOld { get; }

        protected static string FileName(string name) => name.GetValidFilename().Replace(' ', '_') + ".json";

        protected virtual string GetPath(MyCollection collection) =>
            Path.Combine(CollectionsDirectory, FileName(collection.Name.Value));

        public void SaveCollection(MyCollection collection)
        {
            string? previous = collection.SavedPath;
            string path = GetPath(collection);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            collection.EncodeScores();

            string json = JsonConvert.SerializeObject(collection, Formatting.Indented);
            File.WriteAllText(path + ".tmp", json);
            File.Move(path + ".tmp", path, true);
            collection.SavedPath = path;

            if (previous != null && !string.Equals(previous, path, System.StringComparison.OrdinalIgnoreCase))
                File.Delete(previous);
        }
    }

    public abstract class CollectionManager<T> : CollectionManager where T : MyCollection
    {
        protected static T? ReadCollection(string path)
        {
            using var stream = File.OpenText(path);
            using var reader = new JsonTextReader(stream);
            var collection = JsonSerializer.CreateDefault().Deserialize<T>(reader);
            if (collection != null)
                collection.SavedPath = path;

            return collection;
        }

        protected virtual bool AlreadySaved(T collection) => File.Exists(base.GetPath(collection));

        protected void MigrateOldCollections()
        {
            if (!File.Exists(CollectionsFilePathOld))
                return;

            var old = JsonConvert.DeserializeObject<List<T>>(File.ReadAllText(CollectionsFilePathOld));
            if (old == null)
                return;

            foreach (var collection in old)
            {
                if (collection.ScoreCount > 0 && !AlreadySaved(collection))
                    SaveCollection(collection);
            }

            string backup = CollectionsFilePathOld + ".bak";
            if (File.Exists(backup))
                backup += "." + System.Guid.NewGuid().ToString("N");

            File.Move(CollectionsFilePathOld, backup);
        }
    }
}

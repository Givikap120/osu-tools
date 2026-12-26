// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using osu.Framework.Bindables;
using osu.Game.Extensions;
namespace PerformanceCalculatorGUI.Screens.MyCollections
{
    public abstract class CollectionManager
    {
        protected abstract string CollectionsDirectory { get; }

        public BindableList<MyCollection> Collections { get; protected set; } = [];

        protected abstract void Load();

        private bool loaded = false;

        public void EnsureLoaded()
        {
            if (loaded)
                return;

            Load();
            loaded = true;
        }

        public void SaveCollection(MyCollection collection)
        {
            if (!Directory.Exists(CollectionsDirectory))
                Directory.CreateDirectory(CollectionsDirectory);

            if (collection.Scores.Count == 0) return;

            collection.EncodeScores();

            // Make a safe filename from the collection name
            const string extension = ".json";
            string filename = collection.Name.Value.GetValidFilename().Replace(' ', '_');

            filename = $"{filename}{extension}";

            string json = JsonConvert.SerializeObject(collection, Formatting.Indented);
            File.WriteAllText(Path.Combine(CollectionsDirectory, filename), json);
        }

        public void SaveAllCollections()
        {
            if (!Directory.Exists(CollectionsDirectory))
                Directory.CreateDirectory(CollectionsDirectory);

            filterSameColletions();

            foreach (string file in Directory.EnumerateFiles(CollectionsDirectory, "*.json"))
                File.Delete(file);

            foreach (var collection in Collections)
                SaveCollection(collection);
        }

        private void filterSameColletions()
        {
            var filtered = Collections
                            .GroupBy(c => c.Name)
                            .Select(group => group
                                .OrderByDescending(c => c.Scores.Count)
                                .First())
                            .ToList();

            Collections.Clear();

            foreach (var item in filtered)
                Collections.Add(item);
        }
    }

    public abstract class CollectionManager<T> : CollectionManager where T : MyCollection
    {
        protected override void Load()
        {
            Collections = [.. loadCollectionList(CollectionsDirectory)];
            if (migrateOldCollections(Collections)) SaveAllCollections();
        }

        private List<MyCollection> loadCollectionList(string folderPath)
        {
            if (!Directory.Exists(folderPath))
                Directory.CreateDirectory(folderPath);

            var result = new List<MyCollection>();

            foreach (string file in Directory.EnumerateFiles(folderPath, "*.json"))
            {
                string json = File.ReadAllText(file);
                var collection = JsonConvert.DeserializeObject<T>(json);

                if (collection == null)
                    continue;

                result.Add(collection);
            }

            return result;
        }

        #region legacy

        protected abstract string CollectionsFilePathOld { get; }

        private bool migrateOldCollections(BindableList<MyCollection> list)
        {
            if (!File.Exists(CollectionsFilePathOld))
                return false;

            var collectionsOld = loadCollectionListOld();

            foreach (var oldCollection in collectionsOld)
            {
                bool exists = list.Any(c => c.Name == oldCollection.Name);

                if (!exists)
                    list.Add(oldCollection);
            }

            File.Delete(CollectionsFilePathOld);
            return true;
        }

        private List<T> loadCollectionListOld()
        {
            if (!File.Exists(CollectionsFilePathOld)) return [];

            var result = JsonConvert.DeserializeObject<List<T>>(File.ReadAllText(CollectionsFilePathOld)) ?? [];
            result = result.Where(c => c.EncodedScores.Count > 0).ToList();

            return result;
        }

        #endregion
    }
}

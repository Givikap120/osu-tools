// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System.IO;
using osu.Framework.Bindables;

namespace PerformanceCalculatorGUI.Screens.MyCollections
{
    public class ScreenCollectionManager : CollectionManager<MyCollection>
    {
        protected override string CollectionsDirectory => "collections_custom";
        protected override string CollectionsFilePathOld => "collections.json";

        public BindableList<MyCollection> Collections { get; } = [];
        public MyCollection? ActiveCollection;
        private bool loaded;

        protected override string GetPath(MyCollection collection)
        {
            string path = base.GetPath(collection);
            if (collection.SavedPath == path || !File.Exists(path))
                return path;

            string stem = Path.GetFileNameWithoutExtension(path);
            for (int i = 2; ; i++)
            {
                string candidate = Path.Combine(CollectionsDirectory, $"{stem}_{i}.json");
                if (candidate == collection.SavedPath || !File.Exists(candidate))
                    return candidate;
            }
        }

        public void EnsureLoaded()
        {
            if (loaded)
                return;

            Directory.CreateDirectory(CollectionsDirectory);
            MigrateOldCollections();

            Collections.Clear();
            foreach (string file in Directory.EnumerateFiles(CollectionsDirectory, "*.json"))
            {
                var collection = ReadCollection(file);
                if (collection == null)
                    continue;

                Collections.Add(collection);
            }

            if (Collections.Count == 0)
                Collections.Add(new MyCollection("Test Collection", 1, 0));

            loaded = true;
        }

        public void DeleteCollection(MyCollection collection)
        {
            if (collection.SavedPath != null)
                File.Delete(collection.SavedPath);

            if (ActiveCollection == collection)
                ActiveCollection = null;

            Collections.Remove(collection);
        }
    }
}

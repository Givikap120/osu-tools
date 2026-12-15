// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Linq;
using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays;
using osu.Game.Overlays.Dialog;
using PerformanceCalculatorGUI.Components;

namespace PerformanceCalculatorGUI.Screens.MyCollections
{
    public partial class CollectionsScreenScorePopover : ScorePopover
    {
        [Resolved]
        private DialogOverlay dialogOverlay { get; set; }

        [Resolved]
        private ScreenCollectionManager collections { get; set; }

        private readonly MyCollectionsScreen parent;
        private readonly ExtendedProfileScore drawableScore;
        private LabelledNumberBox scoreIndexTextBox;

        public CollectionsScreenScorePopover(MyCollectionsScreen parent, ExtendedProfileScore drawableScore) : base(drawableScore.Score)
        {
            this.parent = parent;
            this.drawableScore = drawableScore;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            CollectionScore collectionScore = (CollectionScore)Score.Score;

            Buttons.Add(new GridContainer
            {
                RelativeSizeAxes = Axes.X,
                Height = 40,
                ColumnDimensions = new[]
                {
                    new Dimension(),
                    new Dimension(GridSizeMode.Absolute, 80)
                },
                Content = new[]
                {
                    new Drawable[]
                    {
                        new Container
                        {
                            RelativeSizeAxes = Axes.Both,
                            Padding = new MarginPadding { Right = 5 },
                            Child = scoreIndexTextBox = new LabelledNumberBox
                            {
                                RelativeSizeAxes = Axes.X,
                                Label = "Score Index",
                                Text = parent.CurrentCollection!.Scores.IndexOf(collectionScore).ToString()
                            }
                        },
                        new RoundedButton
                        {
                            RelativeSizeAxes = Axes.X,
                            Height = 40,
                            Text = "Apply",
                            Action = () =>
                            {
                                var collection = parent.CurrentCollection!;
                                var scores = collection.Scores;
                                int currentIndex = scores.IndexOf(collectionScore);

                                if (currentIndex == -1 || !int.TryParse(scoreIndexTextBox.Text, out int newIndex))
                                {
                                    PopOut();
                                    return;
                                }

                                if (newIndex == -1)
                                {
                                    for (int i = 0; i < scores.Count / 2; i++)
                                    {
                                        int j = scores.Count - 1 - i;
                                        (scores[i], scores[j]) = (scores[j], scores[i]);
                                    }

                                    collections.SaveCollection(collection);
                                    parent.RefreshSorting();
                                    PopOut();
                                    return;
                                }

                                newIndex = Math.Clamp(newIndex, 0, scores.Count - 1);

                                if (newIndex != currentIndex)
                                {
                                    scores.RemoveAt(currentIndex);
                                    scores.Insert(newIndex, collectionScore);

                                    collections.SaveCollection(collection);
                                    parent.RefreshSorting();
                                }

                                PopOut();
                            }
                        }
                    }
                }
            });

            if (collections.ActiveCollection != null && collections.ActiveCollection != parent.CurrentCollection) Buttons.Add(new RoundedButton
            {
                RelativeSizeAxes = Axes.X,
                Text = "Add score to active collection",
                Action = () =>
                {
                    collections.ActiveCollection.Scores.Insert(0, collectionScore);
                    collections.SaveCollection(collections.ActiveCollection);
                    PopOut();
                }
            });

            Buttons.Add(new RoundedButton
            {
                RelativeSizeAxes = Axes.X,
                Text = "Delete score from collection",
                Action = () =>
                {
                    dialogOverlay.Push(new ConfirmDialog("Are you sure?", () =>
                    {
                        parent.DeleteScoreFromCollection(drawableScore);
                    }));

                    PopOut();
                }
            });
        }
    }
}

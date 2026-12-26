// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using osu.Framework.Allocation;
using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Events;
using osu.Framework.Logging;
using osu.Game.Beatmaps;
using osu.Game.Database;
using osu.Game.Graphics;
using osu.Game.Graphics.Containers;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Overlays;
using osu.Game.Rulesets;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osuTK;
using osuTK.Graphics;
using osuTK.Input;
using PerformanceCalculatorGUI.Components;
using PerformanceCalculatorGUI.Components.TextBoxes;
using PerformanceCalculatorGUI.Configuration;
using osu.Framework.Platform;
using ButtonState = PerformanceCalculatorGUI.Components.ButtonState;
using osu.Game.Graphics.UserInterface;
using osu.Game.Overlays.Dialog;
using PerformanceCalculatorGUI.Screens.MyCollections;

namespace PerformanceCalculatorGUI.Screens.Profile
{
    public partial class ProfileScreen : PerformanceCalculatorScreen, ICanCalculateCollection
    {
        [Cached]
        private OverlayColourProvider colourProvider = new OverlayColourProvider(OverlayColourScheme.Plum);

        private StatefulButton calculationButton = null!;
        
        private VerboseLoadingLayer loadingLayer = null!;

        private GridContainer layout = null!;

        private FillFlowContainer<ExtendedProfileScore> scores = null!;

        private LabelledTextBox usernameTextBox = null!;
        private Container userPanelContainer = null!;
        private UserCard? userPanel;
        private FillFlowContainer switchesContainer = null!;

        private GridContainer setupContainer = null!;
        private Container profileImportTypeContainer = null!;
        private OsuEnumDropdown<ProfileCalculationType> profileImportTypeDropdown = null!;

        private RoundedButton overwriteValuesButton = null!;
        private StatefulButton resetFromServerButton = null!;
        private RealmSettingsMenu settingsMenu = null!;

        private SwitchButton includePinnedCheckbox = null!;
        private SwitchButton includeFirstsCheckbox = null!;
        private SwitchButton onlyDisplayBestCheckbox = null!;
        private SwitchButton deltaModeCheckbox = null!;

        private OsuSpriteText includePinnedCheckboxText = null!;
        private OsuSpriteText includeFirstsCheckboxText = null!;
        private OsuSpriteText onlyDisplayBestCheckboxText = null!;
        private OsuSpriteText deltaModeCheckboxText = null!;

        private CancellationTokenSource? calculationCancellatonToken;

        private OverlaySortTabControl<ProfileSortCriteria> sortingTabControl = null!;
        private readonly Bindable<ProfileSortCriteria> sorting = new Bindable<ProfileSortCriteria>(ProfileSortCriteria.Local);

        private RecalculationPlayer? currentPlayer;

        [Resolved]
        private NotificationDisplay notificationDisplay { get; set; } = null!;

        [Resolved]
        private APIManager apiManager { get; set; } = null!;

        [Resolved]
        private Bindable<RulesetInfo> ruleset { get; set; } = null!;

        [Resolved]
        private RulesetStore rulesets { get; set; } = null!;

        [Resolved]
        private GameHost gameHost { get; set; } = null!;

        [Resolved]
        private SettingsManager configManager { get; set; } = null!;

        [Resolved]
        private DialogOverlay dialogOverlay { get; set; } = null!;

        public override bool ShouldShowConfirmationDialogOnSwitch => false;

        private const float username_container_height = 40;
        private const int max_api_scores = 200;
        private const int max_api_scores_in_one_query = 100;

        public IEnumerable<ScoreInfo?> GetProfileScores() => scores.Children.Select(s => (ScoreInfo)s.Score.Score);

        public ProfileScreen()
        {
            RelativeSizeAxes = Axes.Both;
        }

        [BackgroundDependencyLoader]
        private void load()
        {
            calculationButton = new StatefulButton("Calculate")
            {
                Width = 200,
                Height = username_container_height,
                Action = () => { calculateProfiles(usernameTextBox.Current.Value); }
            };

            usernameTextBox = new ExtendedLabelledTextBox
            {
                RelativeSizeAxes = Axes.X,
                Anchor = Anchor.TopLeft,
                Label = "Username(s)",
                PlaceholderText = "peppy, rloseise, peppy2",
                CommitOnFocusLoss = false
            };

            profileImportTypeContainer = new Container
            {
                Width = 150,
                Child = profileImportTypeDropdown = new OsuEnumDropdown<ProfileCalculationType>
                {
                    RelativeSizeAxes = Axes.X,
                    Current = { Value = ProfileCalculationType.Collection }
                },
            };

            includePinnedCheckbox = new SwitchButton
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Current = { Value = false },
            };

            includePinnedCheckboxText = new OsuSpriteText
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Font = OsuFont.Torus.With(weight: FontWeight.SemiBold, size: 14),
                UseFullGlyphHeight = false,
                Text = "Include pinned scores"
            };

            includeFirstsCheckbox = new SwitchButton
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Current = { Value = false },
            };

            includeFirstsCheckboxText = new OsuSpriteText
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Font = OsuFont.Torus.With(weight: FontWeight.SemiBold, size: 14),
                UseFullGlyphHeight = false,
                Text = "Include first place scores"
            };

            onlyDisplayBestCheckbox = new SwitchButton
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Current = { Value = false },
            };

            onlyDisplayBestCheckboxText = new OsuSpriteText
            {
                Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft,
                Font = OsuFont.Torus.With(weight: FontWeight.SemiBold, size: 14),
                UseFullGlyphHeight = false,
                Text = "Only display best score on each beatmap"
            };

            resetFromServerButton = new StatefulButton("Reset from server")
            {
                Width = 170,
                Height = username_container_height,
                BackgroundColour = colourProvider.Background1,
                Action = () =>
                {
                    dialogOverlay.Push(new ConfirmDialog("Do you really want to reset all scores to new values from server?", () =>
                    {
                        if (currentPlayer != null) resetPlayerCollectionFromServer(currentPlayer.Name);
                    }));
                }
            };

            settingsMenu = new RealmSettingsMenu();

            deltaModeCheckbox = this.ConstructDeltaModeCheckbox();
            deltaModeCheckboxText = this.ConstructDeltaModeCheckboxText();
            overwriteValuesButton = this.ConstructOverwriteValuesButton(username_container_height);

            InternalChildren = new Drawable[]
            {
                new Box
                {
                    RelativeSizeAxes = Axes.Both,
                    Colour = colourProvider.Background6
                },
                layout = new GridContainer
                {
                    RelativeSizeAxes = Axes.Both,
                    ColumnDimensions = new[] { new Dimension() },
                    RowDimensions = new[]
                    {
                        new Dimension(GridSizeMode.Absolute, username_container_height),
                        new Dimension(GridSizeMode.Absolute),
                        new Dimension(GridSizeMode.AutoSize),
                        new Dimension()
                    },
                    Content = new[]
                    {
                        new Drawable[]
                        {
                            setupContainer = new GridContainer
                            {
                                Name = "Setup",
                                Height = username_container_height,
                                RelativeSizeAxes = Axes.X,
                                Depth = -1,
                                //ColumnDimensions = new[]
                                //{
                                //    new Dimension(),
                                //    new Dimension(GridSizeMode.Absolute, 130f),
                                //    new Dimension(GridSizeMode.Absolute, 150f)
                                //},
                                //RowDimensions = new[]
                                //{
                                //    new Dimension(GridSizeMode.AutoSize)
                                //},
                                //Content = new[]
                                //{
                                //    new Drawable[]
                                //    {
                                //        usernameTextBox,
                                //        new FavouritesDropdown
                                //        {
                                //            RelativeSizeAxes = Axes.X,
                                //            CurrentUsers = currentUsers
                                //        },
                                //        calculationButton
                                //    }
                                //}
                            },
                        },
                        new Drawable[]
                        {
                            userPanelContainer = new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Depth = 10
                            }
                        },
                        new Drawable[]
                        {
                            new Container
                            {
                                RelativeSizeAxes = Axes.X,
                                AutoSizeAxes = Axes.Y,
                                Depth = 10,
                                Children = new Drawable[]
                                {
                                    switchesContainer = new FillFlowContainer
                                    {
                                        AutoSizeAxes = Axes.Both,
                                        Direction = FillDirection.Horizontal,
                                        Margin = new MarginPadding { Vertical = 2, Left = 10 },
                                        Spacing = new Vector2(5)
                                    },
                                    sortingTabControl = new OverlaySortTabControl<ProfileSortCriteria>
                                    {
                                        Anchor = Anchor.CentreRight,
                                        Origin = Anchor.CentreRight,
                                        Margin = new MarginPadding { Right = 22 },
                                        Current = { BindTarget = sorting },
                                        Alpha = 0
                                    }
                                }
                            }
                        },
                        new Drawable[]
                        {
                            new OsuScrollContainer(Direction.Vertical)
                            {
                                RelativeSizeAxes = Axes.Both,
                                Depth = 10,
                                Child = scores = new FillFlowContainer<ExtendedProfileScore>
                                {
                                    RelativeSizeAxes = Axes.X,
                                    AutoSizeAxes = Axes.Y,
                                    Direction = FillDirection.Vertical
                                }
                            }
                        },
                    }
                },
                loadingLayer = new VerboseLoadingLayer(true)
                {
                    RelativeSizeAxes = Axes.Both
                }
            };

            usernameTextBox.OnCommit += (_, _) => { calculateProfiles(usernameTextBox.Current.Value); };
            sorting.ValueChanged += e => { updateSorting(e.NewValue); };

            profileImportTypeDropdown.Current.BindValueChanged(val =>
            {
                calculationCancellatonToken?.Cancel();
                currentPlayer = null;
                currentProfile = null;
                switch (val.NewValue)
                {
                    case ProfileCalculationType.Server:
                        setupContainer.ColumnDimensions = new[]
                        {
                            new Dimension(),
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(GridSizeMode.AutoSize)
                        };
                        setupContainer.Content = new[]
                        {
                            new Drawable[]
                            {
                                usernameTextBox,
                                profileImportTypeContainer,
                                calculationButton
                            }
                        };
                        break;

                    case ProfileCalculationType.Collection:
                        setupContainer.ColumnDimensions = new[]
                        {
                            new Dimension(),
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(GridSizeMode.AutoSize)
                        };
                        setupContainer.Content = new[]
                        {
                            new Drawable[]
                            {
                                usernameTextBox,
                                overwriteValuesButton,
                                resetFromServerButton,
                                profileImportTypeContainer,
                                calculationButton
                            }
                        };
                        switchesContainer.Clear(false);
                        switchesContainer.Children = new Drawable[]
                        {
                            includePinnedCheckbox,
                            includePinnedCheckboxText,
                            includeFirstsCheckbox,
                            includeFirstsCheckboxText,
                            onlyDisplayBestCheckbox,
                            onlyDisplayBestCheckboxText,
                            deltaModeCheckbox,
                            deltaModeCheckboxText
                        };
                        break;

                    case ProfileCalculationType.Realm:
                        setupContainer.ColumnDimensions = new[]
                        {
                            new Dimension(),
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(GridSizeMode.AutoSize),
                            new Dimension(GridSizeMode.AutoSize)
                        };
                        setupContainer.Content = new[]
                        {
                            new Drawable[]
                            {
                                usernameTextBox,
                                profileImportTypeContainer,
                                calculationButton,
                                settingsMenu
                            }
                        };
                        break;
                }

                if (val.NewValue != ProfileCalculationType.Collection)
                {
                    switchesContainer.Clear(false);
                    switchesContainer.Children = new Drawable[]
                    {
                        includePinnedCheckbox,
                        includePinnedCheckboxText,
                        includeFirstsCheckbox,
                        includeFirstsCheckboxText,
                        onlyDisplayBestCheckbox,
                        onlyDisplayBestCheckboxText
                    };
                }
            }, true);

            usernameTextBox.OnCommit += (_, _) => { calculateProfiles(usernameTextBox.Current.Value); };
        }

        private bool isCalculating = false;

        private void addScoreToUI(ExtendedScore score, bool calculatingSingleProfile) => Schedule(() => scores.Add(new ExtendedProfileScore(score, !calculatingSingleProfile)
        {
            PopoverMaker = () => new ProfileScreenScorePopover(score, this)
        }));

        private void calculateProfiles(string usernameString)
        {
            if (isCalculating) return;

            string[] usernames = usernameString.Split(", ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            usernames = usernames.Distinct().ToArray();

            isCalculating = true;

            Task? calculateProfileTask = profileImportTypeDropdown.Current.Value switch
            {
                ProfileCalculationType.Server =>
                    calculateProfilesFromServer(usernames),

                ProfileCalculationType.Collection =>
                    calculateProfileFromCollection(usernames.First()),

                ProfileCalculationType.Realm =>
                    calculateProfileFromRealm(usernames.First()),

                _ => throw new InvalidOperationException(
                    $"Unknown ProfileCalculationType: {profileImportTypeDropdown.Current.Value}")
            };

            calculateProfileTask.ContinueWith(_ => isCalculating = false, TaskContinuationOptions.None);
        }

        private decimal playcountBonusPP = 0;

        private Task calculateProfilesFromServer(string[] usernames, Action<List<ExtendedScore>>? onCalculated = null)
        {
            if (usernames.Length < 1)
            {
                usernameTextBox.FlashColour(Color4.Red, 1);
                return Task.CompletedTask;
            }

            calculationCancellatonToken?.Cancel();
            calculationCancellatonToken?.Dispose();

            loadingLayer.Show();
            calculationButton.State.Value = ButtonState.Loading;

            scores.Clear();

            calculationCancellatonToken = new CancellationTokenSource();
            var token = calculationCancellatonToken.Token;

            return Task.Run(async () =>
            {
                Schedule(() =>
                {
                    if (userPanel != null)
                        userPanelContainer.Remove(userPanel, true);

                    sortingTabControl.Alpha = 1.0f;
                    sortingTabControl.Current.Value = ProfileSortCriteria.Local;

                    layout.RowDimensions = new[]
                    {
                        new Dimension(GridSizeMode.Absolute, username_container_height),
                        new Dimension(GridSizeMode.AutoSize),
                        new Dimension(GridSizeMode.AutoSize),
                        new Dimension()
                    };
                });

                if (token.IsCancellationRequested)
                    return;

                var plays = new List<ExtendedScore>();
                var players = new List<APIUser>();

                bool calculatingSingleProfile = usernames.Length == 1;
                bool addScoreImmediately = !onlyDisplayBestCheckbox.Current.Value;

                var rulesetInstance = ruleset.Value.CreateInstance();

                foreach (string username in usernames)
                {
                    try
                    {
                        Schedule(() => loadingLayer.Text.Value = $"Getting {username} user data...");

                        var player = await apiManager.GetJsonFromApi<APIUser>($"users/{username}/{ruleset.Value.ShortName}").ConfigureAwait(false);
                        players.Add(player);

                        currentPlayer = new RecalculationPlayer(player);

                        Schedule(() => loadingLayer.Text.Value = $"Calculating {player.Username} top scores...");

                        var apiScores = new List<SoloScoreInfo>();

                        for (int i = 0; i < max_api_scores; i += max_api_scores_in_one_query)
                        {
                            apiScores.AddRange(await apiManager.GetJsonFromApi<List<SoloScoreInfo>>($"users/{player.OnlineID}/scores/best?mode={ruleset.Value.ShortName}&limit={max_api_scores_in_one_query}&offset={i}").ConfigureAwait(false));
                            await Task.Delay(200, token).ConfigureAwait(false);
                        }

                        if (includePinnedCheckbox.Current.Value)
                        {
                            var pinnedScores = await apiManager.GetJsonFromApi<List<SoloScoreInfo>>($"users/{player.OnlineID}/scores/pinned?mode={ruleset.Value.ShortName}&limit={max_api_scores_in_one_query}")
                                                               .ConfigureAwait(false);
                            apiScores = apiScores.Concat(pinnedScores.Where(p => apiScores.All(b => b.ID != p.ID)).ToArray()).ToList();
                        }

                        if (includeFirstsCheckbox.Current.Value)
                        {
                            var firstScores = await apiManager.GetJsonFromApi<List<SoloScoreInfo>>($"users/{player.OnlineID}/scores/firsts?mode={ruleset.Value.ShortName}&limit={max_api_scores_in_one_query}")
                                                              .ConfigureAwait(false);
                            apiScores = apiScores.Concat(firstScores.Where(p => apiScores.All(b => b.ID != p.ID)).ToArray()).ToList();
                        }

                        foreach (var score in apiScores)
                        {
                            if (token.IsCancellationRequested)
                                return;

                            var working = ProcessorWorkingBeatmap.FromFileOrId(score.BeatmapID.ToString(), cachePath: configManager.GetBindable<string>(Settings.CachePath).Value);

                            Schedule(() => loadingLayer.Text.Value = $"Calculating {working.Metadata} (ID = {working.BeatmapInfo.OnlineID})");

                            Mod[] mods = score.Mods.Select(x => x.ToMod(rulesetInstance)).ToArray();

                            var scoreInfo = score.ToScoreInfo(rulesets, working.BeatmapInfo);

                            var parsedScore = new ProcessorScoreDecoder(working).Parse(scoreInfo);

                            var difficultyCalculator = rulesetInstance.CreateDifficultyCalculator(working);
                            var difficultyAttributes = difficultyCalculator.Calculate(mods);

                            // adjustAccuracy(parsedScore, 0.99, difficultyCalculator);

                            var performanceCalculator = rulesetInstance.CreatePerformanceCalculator();
                            if (performanceCalculator == null)
                                continue;

                            double? livePp = score.PP;
                            var perfAttributes = await performanceCalculator.CalculateAsync(parsedScore.ScoreInfo, difficultyAttributes, token).ConfigureAwait(false);
                            score.PP = perfAttributes.Total;

                            var extendedScore = new ExtendedScore(parsedScore.ScoreInfo, livePp, difficultyAttributes, perfAttributes);
                            plays.Add(extendedScore);

                            if (addScoreImmediately) addScoreToUI(extendedScore, calculatingSingleProfile);
                        }
                    }
                    catch (Exception ex)
                    {
                        Logger.Log(ex.ToString(), level: LogLevel.Error);
                        notificationDisplay.Display(new Notification($"Failed to calculate {username}: {ex.Message}"));
                        onCalculated = null;
                    }
                }

                if (token.IsCancellationRequested)
                    return;

                calculatingSingleProfile = players.Count == 1;

                // Add user card if only calculating single profile
                if (calculatingSingleProfile)
                {
                    Schedule(() =>
                    {
                        userPanelContainer.Add(userPanel = new UserCard(players[0])
                        {
                            RelativeSizeAxes = Axes.X
                        });
                    });
                }

                // Filter plays if only displaying best score on each beatmap
                if (onlyDisplayBestCheckbox.Current.Value)
                {
                    Schedule(() => loadingLayer.Text.Value = "Filtering plays");

                    var filteredPlays = new List<ExtendedScore>();

                    // List of all beatmap IDs in plays without duplicates
                    var beatmapIDs = plays.Select(x => x.Score.Beatmap?.OnlineID).Distinct().ToList();

                    foreach (int? id in beatmapIDs)
                    {
                        var bestPlayOnBeatmap = plays.Where(x => x.Score.Beatmap?.OnlineID == id).OrderByDescending(x => x.PerformanceAttributes?.Total).First();
                        filteredPlays.Add(bestPlayOnBeatmap);
                    }

                    plays = filteredPlays;
                }

                var localOrdered = plays.OrderByDescending(x => x.PerformanceAttributes?.Total).ToList();
                var liveOrdered = plays.OrderByDescending(x => x.LivePP ?? 0).ToList();

                Schedule(() =>
                {
                    foreach (var play in plays)
                    {
                        if (!addScoreImmediately) addScoreToUI(play, calculatingSingleProfile);

                        if (play.LivePP != null)
                        {
                            play.Position.Value = localOrdered.IndexOf(play) + 1;
                            play.PositionChange.Value = liveOrdered.IndexOf(play) - localOrdered.IndexOf(play);
                        }
                    }
                });

                if (calculatingSingleProfile)
                {
                    var player = players.First();

                    decimal totalLocalPP = 0;

                    for (int i = 0; i < localOrdered.Count; i++)
                        totalLocalPP += (decimal)(Math.Pow(0.95, i) * localOrdered[i].PerformanceAttributes?.Total ?? 0);

                    decimal totalLivePP = player.Statistics.PP ?? (decimal)0.0;

                    decimal nonBonusLivePP = 0;
                    for (int i = 0; i < liveOrdered.Count; i++)
                        nonBonusLivePP += (decimal)(Math.Pow(0.95, i) * (liveOrdered[i].LivePP ?? 0));

                    // This is correct implementation but I'm not using it for the sake of accuracy
                    // https://github.com/ppy/osu-queue-score-statistics/blob/842653412d66eef527f7b7067b7cf50e886de954/osu.Server.Queues.ScoreStatisticsProcessor/Helpers/UserTotalPerformanceAggregateHelper.cs#L36-L38
                    // this might be slightly incorrect for some profiles due to the deduplication happening on the osu-queue-score-statistics side which we can't account for here
                    //decimal playcountBonusPP = (decimal)((417.0 - 1.0 / 3.0) * (1.0 - Math.Pow(0.995, Math.Min(player.BeatmapPlayCountsCount, 1000))));

                    playcountBonusPP = (totalLivePP - nonBonusLivePP);
                    playcountBonusPP = Math.Max(playcountBonusPP, (decimal)(416.6667 * (1 - Math.Pow(0.995, localOrdered.Count))));

                    totalLocalPP += playcountBonusPP;

                    if (!token.IsCancellationRequested)
                        onCalculated?.Invoke(plays);

                    Schedule(() =>
                    {
                        if (userPanel != null)
                        {
                            userPanel.Data.Value = new UserCardData
                            {
                                LivePP = totalLivePP,
                                LocalPP = totalLocalPP,
                                PlaycountPP = playcountBonusPP
                            };
                        }
                    });
                }
            }, token).ContinueWith(t =>
            {
                Logger.Log(t.Exception?.ToString(), level: LogLevel.Error);
                notificationDisplay.Display(new Notification(t.Exception?.Flatten().Message));
            }, TaskContinuationOptions.OnlyOnFaulted).ContinueWith(t =>
            {
                Schedule(() =>
                {
                    loadingLayer.Hide();
                    calculationButton.State.Value = ButtonState.Done;
                    updateSorting(ProfileSortCriteria.Local);
                });
            }, TaskContinuationOptions.None);
        }

        private void adjustAccuracy(Score score, double accuracy, DifficultyCalculator difficultyCalculator)
        {
            var beatmapProperty = typeof(DifficultyCalculator).GetProperty("Beatmap", BindingFlags.Instance | BindingFlags.NonPublic);
            IBeatmap? beatmap = beatmapProperty?.GetValue(difficultyCalculator) as IBeatmap;

            Dictionary<HitResult, int> statistics = new Dictionary<HitResult, int>();

            int? sliderbreaks = score.ScoreInfo.IsLegacyScore ? null : score.ScoreInfo.Statistics.GetValueOrDefault(HitResult.LargeTickMiss);
            int? sliderTailMisses = score.ScoreInfo.IsLegacyScore ? null : score.ScoreInfo.MaximumStatistics.GetValueOrDefault(HitResult.SliderTailHit) - score.ScoreInfo.Statistics.GetValueOrDefault(HitResult.SliderTailHit);

            statistics = RulesetHelper.GenerateHitResultsForRuleset(ruleset.Value, accuracy, beatmap!, score.ScoreInfo.Mods, score.ScoreInfo.Statistics.GetValueOrDefault(HitResult.Miss), null, null, sliderbreaks, sliderTailMisses);

            accuracy = RulesetHelper.GetAccuracyForRuleset(ruleset.Value, beatmap!, statistics, score.ScoreInfo.Mods);

            score.ScoreInfo.Statistics = statistics;
            score.ScoreInfo.Accuracy = accuracy;
            score.ScoreInfo.Rank = StandardisedScoreMigrationTools.ComputeRank(score.ScoreInfo);
        }

        protected override void Dispose(bool isDisposing)
        {
            base.Dispose(isDisposing);

            calculationCancellatonToken?.Cancel();
            calculationCancellatonToken?.Dispose();
            calculationCancellatonToken = null;
        }

        protected override bool OnKeyDown(KeyDownEvent e)
        {
            if (e.Key == Key.Escape && calculationCancellatonToken?.IsCancellationRequested == false)
            {
                calculationCancellatonToken?.Cancel();
            }

            return base.OnKeyDown(e);
        }

        private void updateSorting(ProfileSortCriteria sortCriteria)
        {
            if (!scores.Children.Any())
                return;

            if (profileImportTypeDropdown.Current.Value == ProfileCalculationType.Realm)
                return;

            ExtendedProfileScore[] sortedScores;

            switch (sortCriteria)
            {
                case ProfileSortCriteria.Live:
                    sortedScores = scores.Children.OrderByDescending(x => (x.Score).LivePP).ToArray();
                    break;

                case ProfileSortCriteria.Local:
                    sortedScores = scores.Children.OrderByDescending(x => x.Score.PerformanceAttributes?.Total).ToArray();
                    break;

                case ProfileSortCriteria.StarRating:
                    sortedScores = scores.Children.OrderByDescending(x => x.Score.DifficultyAttributes.StarRating).ToArray();
                    break;

                case ProfileSortCriteria.Difference:
                    sortedScores = scores.Children.OrderByDescending(x => x.Score.PerformanceAttributes?.Total - (x.Score).LivePP).ToArray();
                    break;

                case ProfileSortCriteria.Percentage:
                    sortedScores = scores.Children.OrderByDescending(x => x.Score.PerformanceAttributes?.Total / (x.Score).LivePP).ToArray();
                    break;

                default:
                    throw new ArgumentOutOfRangeException(nameof(sortCriteria), sortCriteria, null);
            }

            DifferenceMode differenceMode = sortCriteria.GetDifferenceMode();

            for (int i = 0; i < sortedScores.Length; i++)
            {
                scores.SetLayoutPosition(sortedScores[i], i);
                sortedScores[i].DifferenceMode = differenceMode;
            }
        }
    }
}

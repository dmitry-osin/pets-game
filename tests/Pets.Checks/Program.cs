using Pets.Checks;

var checks = new (string Group, Action Run)[]
{
    ("01", SessionStartTests.NewLeaf),
    ("02-13", HouseEntryTests.Addressed),
    ("02-13", HouseEntryTests.General),
    ("02-13", HouseEntryTests.PassThrough),
    ("02-13", HouseEntryTests.Repeat),
    ("02-01", SessionEpochTests.StaleSession),
    ("02-01", SessionEpochTests.LateExit),
    ("02-02", WorldSnapshotTests.RoundTrip),
    ("02-02", WorldSnapshotTests.UnknownVersion),
    ("02-02", WorldSnapshotTests.RejectInvalid),
    ("02-02", WorldSnapshotTests.Malformed),
    ("02-02", WorldSnapshotTests.Care),
    ("02-03", WorldStoreTests.AtomicReplace),
    ("02-03", WorldStoreTests.TwoWriters),
    ("02-03", WorldStoreTests.EmptyOrDenied),
    ("02-03", WorldStoreTests.VerifyTemporary),
    ("02-03", WorldStoreTests.ConcurrentCommits),
    ("02-03", WorldStoreTests.PublishFailure),
    ("02-04", WorldHistoryTests.FourDates),
    ("02-04", WorldHistoryTests.NewestValid),
    ("02-04", WorldHistoryTests.AllBad),
    ("02-04", WorldHistoryTests.RefuseUnsafeRecovery),
    ("02-04", WorldHistoryTests.InterruptedRotation),
    ("02-04", WorldHistoryTests.RetryAfterRecovery),
    ("02-04", WorldHistoryTests.PublicationBoundary),
    ("02-04", WorldHistoryTests.RetryNextDate),
    ("02-05", SaveScheduleTests.SaveOrder),
    ("02-05", SaveScheduleTests.Burst),
    ("02-05", SaveScheduleTests.Dirty),
    ("02-05", SaveScheduleTests.Immediate),
    ("02-05", SaveScheduleTests.Retry),
    ("02-05", SaveScheduleTests.RetryWithNewerResult),
    ("02-05", SaveScheduleTests.WorkerFailure),
    ("02-06", LaunchTests.LegacySettings),
    ("02-06", LaunchTests.RepeatReadOnly),
    ("02-06", LaunchTests.InterruptedIntro),
    ("02-06", LaunchTests.Unreadable),
    ("02-06", LaunchTests.ProfileFormat),
    ("02-06", LaunchTests.TestRoot),
    ("02-07", ResumeTests.FocusEdge),
    ("02-07", ResumeTests.ExitDenied),
    ("02-07", ResumeTests.NoRestart),
    ("02-07", ResumeTests.TitleRoundTrip),
    ("02-09", WorldClockTests.Modes),
    ("02-09", WorldClockTests.Boundaries),
    ("02-09", WorldClockTests.FrameRates),
    ("02-09", WorldClockTests.ResumeNearBoundary),
    ("02-09", WorldClockTests.ResumeTomorrow),
    ("02-09", WorldClockTests.SnapshotVersions),
    ("02-10", RouteTests.Ring),
    ("02-10", RouteTests.SkippedKitchen),
    ("02-10", RouteTests.ReturnStack),
    ("02-10", RouteTests.Resume),
    ("02-10", RouteTests.InvalidRoute),
    ("02-10", RouteTests.BrokenHistory),
    ("02-11", PageGestureTests.FirstOwner),
    ("02-11", PageGestureTests.ShortReverse),
    ("02-11", PageGestureTests.Thresholds),
    ("02-11", PageGestureTests.RapidTurn),
    ("02-11", PageGestureTests.WheelWhileHeld),
    ("03", PauseTests.FocusBoundary),
    ("03", PauseTests.Locked),
    ("03", PauseTests.ManualSurvivesFocus),
    ("03", PauseTests.DuplicateFocus),
    ("03", PauseTests.SleepWithoutFocusChange),
    ("04", GestureTests.Hold),
    ("04", GestureTests.MovedFirst),
    ("04", GestureTests.Jitter),
    ("04", GestureTests.CancelledRelease),
    ("04", GestureTests.FirstPress),
    ("04", GestureTests.FlickAfterRest),
    ("04", GestureTests.Overlap),
    ("09", TouchTests.StrokePause),
    ("09", TouchTests.RollKeepsTouch),
    ("09", TouchTests.NoseTap),
    ("09", TouchTests.FreshStroke),
    ("09", TouchTests.HoldIsReserved),
    ("10", TouchTests.HoldThenMove),
    ("10", TouchTests.InterruptedCarry),
    ("11", ViewModeTests.CloseAllows),
    ("11", ViewModeTests.CloseRejects),
    ("11", ViewModeTests.BellyHold),
    ("12", BasketTests.ReserveCancel),
    ("12", BasketTests.OldestWhole),
    ("12", BasketTests.AllBitten),
    ("12", BasketTests.StaleRefill),
    ("12", BasketTests.ProtectedFruit),
    ("13", FeedingTests.WithdrawBeforeBite),
    ("13", FeedingTests.BiteTwiceSameToken),
    ("13", FeedingTests.AppleOverNose),
    ("13", FeedingTests.CarryMidChew),
    ("13", FeedingTests.EatAfterExchange),
    ("14", CupTests.OneSip),
    ("14", CupTests.CupOverFace),
    ("14", CupTests.Partial),
    ("14", CupTests.Empty),
    ("14", CupTests.PauseFill),
    ("15", BallGestureTests.Click),
    ("15", BallGestureTests.Hold500),
    ("15", BallGestureTests.DragWait900),
    ("15", BallGestureTests.HoldThenMove),
    ("15", BallGestureTests.FastRelease),
    ("15", BallGestureTests.LostCapture),
    ("15", BallGestureTests.EqualFinish),
    ("15", BallGestureTests.SparseMotion),
    ("15", BallGestureTests.LastDirection),
    ("15", BallGestureTests.ReverseAtRelease),
    ("15", BallGestureTests.SmallReleaseNoise),
    ("15", BallGestureTests.FlickWithSlowLastPixel),
    ("16", BallStateTests.HeldInterrupt),
    ("16", BallStateTests.FlyingInterrupt),
    ("16", BallStateTests.ReleaseAfterCancel),
    ("17", BallResponseTests.HeldBeatsChase),
    ("17", BallResponseTests.Airborne),
    ("17", BallResponseTests.RollingAway),
    ("17", BallResponseTests.Approach),
    ("17", BallResponseTests.ContactAfterCatch),
    ("18", ActivityTests.TouchBeatsChase),
    ("18", ActivityTests.HeldAppleBeatsInvite),
    ("18", ActivityTests.FinishSipBeforeLift),
    ("18", ActivityTests.IgnoredInvite),
    ("18", ActivityTests.NoAutonomousFeeding),
    ("19", HintTests.OneWishOnly),
    ("19", HintTests.Idle),
    ("19", HintTests.InputStopsDemo),
    ("19", HintTests.DemoConsumesNothing),
    ("19", HintTests.Rest),
    ("19", HintTests.CloseOrBusy),
    ("19", HintTests.LearnOnlyCompleted),
    ("21", BasketTests.SelectedAppleHitsFlower),
    ("22", ActivityTests.VisitorWhileDrinking),
    ("22", ActivityTests.VisitorWhileFree),
    ("22", ActivityTests.ExpiredVisitor),
    ("26", GreetingTests.Beats),
    ("26", GreetingTests.SkipAtEachBeat),
    ("27", MenuTests.Gear),
    ("27", MenuTests.RejectStart),
    ("27", MenuTests.WindowClose),
    ("28", AudioTests.Defaults),
    ("28", AudioTests.MasterMute),
    ("28", AudioTests.RoundTrip),
    ("29", DisplayTests.RejectOrTimeout),
    ("29", DisplayTests.RelaunchDuringTrial),
    ("29", DisplayTests.Confirm),
    ("29", DisplayTests.AudioSurvivesDisplayChange),
    ("29", DisplayTests.SmallerWorkArea),
};

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: Pets.Checks <group|all>");
    return 2;
}

var selected = checks.Where(c => args[0] == "all" || c.Group == args[0]).ToArray();
if (selected.Length == 0)
{
    Console.Error.WriteLine($"No checks for '{args[0]}'.");
    return 2;
}

int failures = 0;
foreach (var (group, run) in selected)
{
    string name = $"{group}/{run.Method.Name}";
    try
    {
        run();
        Console.WriteLine($"PASS {name}");
    }
    catch (Exception error)
    {
        Console.Error.WriteLine($"FAIL {name}: {error}");
        failures++;
    }
}

Console.WriteLine($"{selected.Length - failures}/{selected.Length} checks passed");
return failures == 0 ? 0 : 1;

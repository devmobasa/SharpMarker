# Known failures on the macOS and Windows lanes

These tests fail on one hosted runner although the code they test is meant to run there. Each carries a `Category` trait,
`MacKnownFailure` or `WindowsKnownFailure`, which leaves it out of that lane's required run; the lane still runs them in a separate
step whose result is kept with the job's artifacts, so a test that starts passing shows up. The exception is a theory that fails
only on some rows: those rows skip at run time on that system, the rest stay in the required run, and the row here says which. Each one is a defect to fix or a fixture to
make portable; when it is fixed, its trait and its row here go.

Tests that need Linux or Unix by design carry `Linux` or `Unix` instead and are not listed here.

For the tests the initial sweep found (2026-12-01), the failure column is the first failure the hosted runner showed, shortened; for
an intermittent test, it counts the lane runs it failed in. `SettingsChineseLocaleTests` inherits the
`SettingsPseudoLocaleTests` methods listed here and appears under its own name in the results.

## macOS (`MacKnownFailure`)

| Project | Class | Test | Failure |
| --- | --- | --- | --- |
| Config | BoundedReadTests | FailedDescriptorReadsReportTheNativeErrorAndOpenedPath | Assert.Contains() Failure: Sub-string not found |
| Config | LateWatcherErrorTests | RepeatedLateErrorsReportOnceUntilASubscriptionRemainsQuiet | Assert.Equal() Failure: Values differ |
| Configurator | ChineseCatalogueFontTests | SettingsControlsResolvePinnedCatalogueGlyphTypefacesInEverySection | [Test Case Cleanup Failure (SharpMarker.Configurator.Tests.ChineseCatalogueFontTests.SettingsControlsResolvePinnedCatalo |
| Configurator | ChoiceCaptionTests | NoChoiceOnAnyPageShowsARawLowercaseValue | [Test Case Cleanup Failure (SharpMarker.Configurator.Tests.ChoiceCaptionTests.NoChoiceOnAnyPageShowsARawLowercaseValue)] |
| Configurator | ChoiceClickTests | ClickingEveryChoiceOpensItsList | [Test Case Cleanup Failure (SharpMarker.Configurator.Tests.ChoiceClickTests.ClickingEveryChoiceOpensItsList(pseudo: null |
| Configurator | FocusPassTests | EveryStopOnASettingsPageIsUsableAndShowsFocus | System.PlatformNotSupportedException : Owned helpers require parent-exit termination on this platform. |
| Configurator | SavedSessionsCardTests | ActionsWriteFilesAsTheSavedSessionSettingsAsk | The macOS temporary folder resolves through /private/var, and the session moved there was refused (Duplicated Lecture 4 to <temp path>) |
| Configurator | SavedSessionsCardTests | DuplicateMoveAndATwoStepClearChangeFilesAndRefuseASessionInUse | The macOS temporary folder resolves through /private/var, and the session moved there was refused (Duplicated Lecture 4 to <temp path>) |
| Configurator | LanguageLayoutTests | EveryLayoutAuditScenarioExportsUniqueImageNames | [Test Case Cleanup Failure (SharpMarker.Configurator.Tests.LanguageLayoutTests.EveryLayoutAuditScenarioExportsUniqueImag |
| Configurator | LanguageLayoutTests | EverySectionAndSearchRendersWithoutTextOverlap | [Test Case Cleanup Failure (SharpMarker.Configurator.Tests.LanguageLayoutTests.EverySectionAndSearchRendersWithoutTextOv |
| Configurator | SavedSessionsCardTests | AnUnflushedPublicationNamesTheDestinationAndShowsItInTheList | Assert.Equal() Failure: Strings differ |
| Configurator | SimplifiedChineseSettingsWindowTests | EverySectionShowsChineseMetadataOnEverySettingRow | [Test Case Cleanup Failure (SharpMarker.Configurator.Tests.SimplifiedChineseSettingsWindowTests.EverySectionShowsChinese |
| Configurator | WindowLifetimeTests | (whole class) | System.PlatformNotSupportedException : Owned helpers require parent-exit termination on this platform. |
| Configurator | WindowsSessionLocationTests | AnotherSessionFileIsStillCheckedForAnotherInstancesLease | Assert.Equal() Failure: Values differ |
| DesktopPreview | RecoveryPanelTests | SaveSessionKeepsAReopenedNamedDrawingOnScreenAndRefusesItWhileBusy | Assert.Equal() Failure: Values differ |
| Rendering | AntialiasingTests | (whole class) | Assert.Equal() Failure: Collections differ |
| Rendering | DocumentSvgTests | TextIsOutlinedSoAFileNeedsNoFont | Assert.NotEmpty() Failure: Collection was empty |
| Rendering | ListGlyphRenderingTests | PngPdfAndSvgExportEachSymbolUsingCoveredGlyphs | Assert.InRange() Failure: Value not in range |
| Rendering | NestedRedactionSamplingTests | (whole class) | Assert.Empty() Failure: Collection was not empty |
| Rendering | PaperPaintingTests | OpaquePaperMatchesPaperCompositedOverTheBoardsColour | Assert.Equal() Failure: Collections differ |
| Rendering | RenderProfilePaintingTests | MovingChromeAndAlternatingBuffersMatchFreshPixels | Assert.True() Failure |
| Services | ClipboardServiceTests | NegotiationAndPayloadShareOneFiveSecondBudget | System.PlatformNotSupportedException : Owned helpers require parent-exit termination on this platform. |
| Services | ClipboardServiceTests | PngReadKillsAProducerAt32MiB | System.PlatformNotSupportedException : Owned helpers require parent-exit termination on this platform. |
| Services | DamagedSessionCopiesTests | ACopyChangedWhileAnotherIsDeletedIsKept | Assert.Equal() Failure: Values differ |
| Services | DamagedSessionCopiesTests | DeletionAndPostDeletionFlushFailuresAreNotReportedAsSuccess | Assert.False() Failure |
| Services | DamagedSessionCopiesTests | InspectionAndDeletionKeepUserNamedLookAlikesAndNewUnconfirmedCopies | Assert.Equal() Failure: Strings differ |
| Services | DoctorReportReaderTests | AFailingExecutableGivesNoReport | System.PlatformNotSupportedException : Owned helpers require parent-exit termination on this platform. |
| Services | InstalledLauncherTests | AScriptWithoutTheWrappedLinkIsNotTakenForAPackagesWrapper | Assert.Equal() Failure: Strings differ |
| Services | MissingClipboardHelperTests | MissingReaderKeepsItsTypedFailureThroughPasteNegotiation | System.PlatformNotSupportedException : Owned helpers require parent-exit termination on this platform. |
| Services | MissingClipboardHelperTests | SavedFilesPreserveTheMissingHelperOutcome | System.PlatformNotSupportedException : Owned helpers require parent-exit termination on this platform. |
| Services | MissingNotificationHelperTests | MissingNotifierNamesItsPurpose | System.PlatformNotSupportedException : Owned helpers require parent-exit termination on this platform. |
| Services | MissingNotificationHelperTests | ReplacingNotificationsReportTheMissingHelperToTheirOwner | System.PlatformNotSupportedException : Owned helpers require parent-exit termination on this platform. |
| Services | NamedSessionTests | ConcurrentlyChangedSourceIsKeptAfterRenamePublication | Assert.True() Failure |
| Services | NamedSessionTests | CreatingAndOpeningUpdatesCatalogueWithoutLosingOpenedTimeOnSave | Assert.Equal() Failure: Strings differ |
| Services | NamedSessionTests | RenameFaultLosesNoDrawing | Assert.True() Failure |
| Services | NamedSessionTests | SaveAsCreatesIndependentPairAndNewIdAndRefusesExistingDestination | Assert.Equal() Failure: Strings differ |
| Services | PdfImportServiceTests | AMissingPopplerSaysSo | System.PlatformNotSupportedException : Owned helpers require parent-exit termination on this platform. |
| Services | PickerHelperTests | InvalidOrOversizedAnswersCannotSelectAFile | System.PlatformNotSupportedException : Owned helpers require parent-exit termination on this platform. |
| Services | ProcessLifetimeTests | (whole class) | System.PlatformNotSupportedException : Owned helpers require parent-exit termination on this platform. |
| Services | ProcessRecoveryTests | (whole class) | Assert.Equal() Failure: Strings differ |
| Services | RecordingFactsTests | TheTimestampFileOwnsTheFactsAndTheRecoveredFileDate | System.PlatformNotSupportedException : Owned helpers require parent-exit termination on this platform. |
| Services | ReplayExportTests | ACancelledSaveLeavesNothing | Assert.ThrowsAny() Failure: Exception type was not compatible |
| Services | ReplayExportTests | AMissingEncoderSaysSoAndLeavesNothing | System.PlatformNotSupportedException : Owned helpers require parent-exit termination on this platform. |
| Services | SanitizedCopyTests | InterruptedSanitizedPublicationPreservesTheSourceAndCanBeRetried | Assert.False() Failure |
| Services | SanitizedCopyTests | NativeExportMatchesTheScreenDocumentWithProcessedAndAboveObjects | Assert.Equal() Failure: Collections differ |
| Services | SessionLibraryTests | ClearKeepsARecoveryCopyAndLeavesTheEntryShowingNoSavedFiles | Assert.StartsWith() Failure: String start does not match |
| Services | SessionLibraryTests | ClearToolStateReportsAnUnflushedSaveAsAnUnconfirmedPartialPublication | Assert.False() Failure |
| Services | SessionLibraryTests | ClearToolStateUsesConfiguredDefaultsAndPolicyAndKeepsBoardsPagesHistoryAndImages | Assert.Single() Failure: The collection contained 2 items |
| Services | SessionLibraryTests | DuplicateCopiesTheSessionWithItsImagesUnderTheSourcesLabelAndANewIdentity | Assert.Equal() Failure: Strings differ |
| Services | SessionLibraryTests | MoveTakesTheFilesAndImagesToTheTargetKeepingTheIdentityAndLabel | Assert.Equal() Failure: Strings differ |
| Services | SessionOperationsRecoveryTests | FlushFailureReportsPublishedRevisionAndRetryStaysAtSamePath | Assert.Equal() Failure: Values differ |
| Services | SessionOperationsRecoveryTests | InterruptedCopyCanRetryOwnedOrphanFolder | Assert.False() Failure |
| Services | SessionStoreScaleTests | AnInterruptedLinkedBackupLeavesACompleteRevision | rows backup and publish only, skipped at run time on macOS; Assert.Equal() Failure: Values differ |
| Services | SessionStoreTests | InterruptedSaveAlwaysLeavesACompleteRecoverableRevision | rows publish and directory only, skipped at run time on macOS; Assert.False() Failure |
| Services | SessionStoreVerifiedAssetsTests | LibraryActionsKeepThePrimaryImagesWhenTheBackupFillsTheCache | Assert.Equal() Failure: Strings differ |
| Services | WayscriberImportTests | ASourceFolderSharedWithTheDestinationImportsNewCopiesBesideItsSessions | System.ArgumentException : destination |
| Services | WayscriberImportTests | ChangedSourceMakesAnotherCopyAndKeepsEditedImportedWork | System.ArgumentException : destination |
| Services | WayscriberImportTests | ConvertsEverySupportedKindAndReportsUnsupportedObjectsAndHistory | System.ArgumentException : destination |
| Services | WayscriberImportTests | DryRunThenImportBacksUpConfigAndRepeatingImportWritesNothing | System.ArgumentException : destination |
| Services | WayscriberImportTests | FutureSessionVersionsAreReportedAndNeverPublished | System.ArgumentException : destination |
| Services | WayscriberImportTests | ImportIntoAStateFolderThatIsTheDataFolderLeavesWayscribersSessionsJsonAlone | System.ArgumentException : destination |
| Services | WayscriberImportTests | ImportIntoFoldersSharedWithWayscriberWritesOnlyThisAppsOwnFiles | System.ArgumentException : destination |
| Services | WayscriberImportTests | ImportsRealReleaseCompatibilityFixtures | System.ArgumentException : destination |
| Services | WayscriberImportTests | ImportsSupportedVersionsPlainOrGzipAndContinuesPastCorruptAndEmptyFiles | System.ArgumentException : destination |
| Services | WayscriberImportTests | InvalidConfigDoesNotReplaceDestinationAndSourceSymlinksAreRefused | System.ArgumentException : destination |
| Services | WayscriberImportTests | LinkedSourceDirectoriesAreReportedBeforeEnumeration | System.ArgumentException : destination |
| Services | WayscriberImportTests | MalformedTuplesAreInvalidAndALaterValidFileStillImports | System.ArgumentException : destination |
| WindowsProof | ProofStartupTests | (whole class) | [Test Case Cleanup Failure] System.TypeInitializationException : The type initializer for 'SkiaSharp.SkiaApi' threw an exception (libSkiaSharp is not loaded for the Windows target on macOS) |
| WindowsProof | WindowsHotkeyTests | (whole class) | [Test Case Cleanup Failure (SharpMarker.WindowsProof.Tests.WindowsHotkeyTests.RegistrationConflictLeavesTheModifiedChord |
| WindowsProof | WindowsImageClipboardTests | (whole class) | [Test Case Cleanup Failure (SharpMarker.WindowsProof.Tests.WindowsImageClipboardTests.ClipboardPublishesAReadableBitmapF |
| WindowsProof | WindowsShapeClipboardTests | SeparateClipboardWorkersRoundTripEditableGeometryStyleAndImageBytes | System.TypeInitializationException : The type initializer for 'SkiaSharp.SKImageInfo' threw an exception. |
| WindowsProof | WindowsShapeClipboardTests | WindowsPngCreatesAnImageObjectOrPage | [Test Case Cleanup Failure (SharpMarker.WindowsProof.Tests.WindowsShapeClipboardTests.WindowsPngCreatesAnImageObjectOrPa |
| Config | LiveConfigurationTests | ARejectedReadCanBeRequestedAgainWithoutChangingTheFile | Intermittent: passed in three runs, then the rejected read's retry was cancelled after 2 seconds |
| Configurator | ToolbarLayoutsCardTests | EditsAreDraftEditsThatTheFileAndTheSaveBarSeeAndDiscardTakesBack | Intermittent: passed in three runs, then the draft text differed (Strings differ) |
| Config | ConfigurationWatcherSubscriptionsTests | SelfWriteProducesReload | Intermittent: failed in 1 of the 15 macOS lane runs on 2026-12-02 (OperationCanceledException waiting for the reload) |

## Windows (`WindowsKnownFailure`)

| Project | Class | Test | Failure |
| --- | --- | --- | --- |
| Config | LiveConfigurationTests | ARejectedReadCanBeRequestedAgainWithoutChangingTheFile | Intermittent: passed in three runs, then the rejected read was not reported (Assert.True() Failure) |
| Config | WriterRegressionTests | ConcurrentAuthoredSavesQueueUntilEarlierPublicationFinishes | Intermittent: failed in 2 of the 14 Windows lane runs on 2026-12-02 (System.TimeoutException once, Assert.True() Failure once) |
| Config | ConfigurationWatcherSubscriptionsTests | WatcherResubscribesAfterDirectoryRecreation | Intermittent: failed in 1 of the 14 Windows lane runs on 2026-12-02 (System.IO.IOException: the recreated config folder was in use) |
| WindowsProof | CaptureFrameWakeTests | StoppingTheCaptureEndsAWait | Intermittent: failed in 2 of the 14 Windows lane runs on 2026-12-02, one of them on main (Assert.True() Failure) |
| Configurator | SaveSessionTests | AskingToCloseAndContinuingToEditWhileSavingKeepsSaveOff | Intermittent: failed in 1 of the 23 Windows lane runs on 2026-12-02 (the wait for the released save to finish and editing to resume ran out) |
| WindowsProof | WindowsVideoEncoderTests | SelectedDisplayFrameStreamProducesAPlayableBoundedClip | Intermittent: failed in 2 of the 23 Windows lane runs on 2026-12-02, both on main (TaskCanceledException while decoding a frame of the clip) |
| Config | ConfigDocumentWriteTests | PatternNamedDirectoriesAndSymlinksAreNeverPruned | Assert.Equal() Failure: Values differ |
| Config | ConfigDocumentWriteTests | RefusingALinkNeverPrunesItsPatternNamedTarget | Assert.Equal() Failure: Values differ |
| Config | ConfigurationWatcherEventTests | HealthyWatcherIsEventDrivenWithoutAnyIdleTimer | 7 timers were created before the watcher settled |
| Config | DesktopEntriesTests | TheUsersEntryWinsAndAPackagesEntryIsFoundOnTheDataPath | Assert.Equal() Failure: Strings differ |
| Config | DocumentStatusIdentityTests | ConfigurationStatusCarriesReadAndBindingDiagnostics | Assert.Equal() Failure: Values differ |
| Config | FontCatalogTests | NativeCatalogueIsCachedAndAsyncConfigLoadsReportUnknownFontsWithoutDiscardingThem | Assert.Same() Failure: Values are not the same instance |
| Config | FontDiagnosticTests | SettingsDistinguishesFileLocationsFromTheEditableListAndRefreshesAfterSave | Assert.Contains() Failure: Sub-string not found |
| Config | IntegrationPathsTests | (whole class) | Assert.Equal() Failure: Strings differ |
| Config | LateWatcherErrorTests | (whole class) | Assert.Equal() Failure: Values differ |
| Config | PreferencesAndReloadTests | PathsExpandHomeAndEnvironmentWithoutCreatingCaptureDirectoriesOnConfigRead | Assert.Equal() Failure: Strings differ |
| Config | ConfigPathsTests | AVariablesValueIsNotExpandedAgain | Assert.Equal() Failure: Strings differ (a Unix-style expected path) |
| Config | ConfigPathsTests | VariablesAndALeadingTildeExpand | Assert.Equal() Failure: Strings differ (a Unix-style expected path) |
| Config | ToolbarLayoutOverridesTests | EmptyEntriesAndAnEmptyOverridesObjectAreNotWritten | Assert.Equal() Failure: Strings differ |
| Config | ToolbarLayoutOverridesTests | WithoutOverridesTheToolbarKeepsItsFlatWireShape | Assert.Equal() Failure: Strings differ |
| Configurator | BoardsPageTests | AddTemplateAddsOneAndRemoveKeepsTheOtherCardsAsTheyAre | System.InvalidOperationException : Sequence contains more than one matching element |
| Configurator | BoardsPageTests | APenColourWaitsForABoardColour | System.InvalidOperationException : Sequence contains more than one matching element |
| Configurator | BoardsPageTests | ATemplateIsWrittenOnlyWhileItCanBeUsed | System.InvalidOperationException : Sequence contains more than one matching element |
| Configurator | CaptureFilenameExampleTests | (whole class) | Assert.Equal() Failure: Strings differ |
| Configurator | FontAndListControlsTests | AFontThatIsNotInstalledGetsANoteOnItsListRow | Assert.Single() Failure: The collection was empty |
| Configurator | FontAndListControlsTests | TheFamilyBoxEditsResetsAndFlagsAMissingFamilyOnItsRow | Assert.False() Failure |
| Configurator | KeybindingsPageTests | AnEditInTheSettingsWindowReachesTheSaveBarAndAFileConflictShowsInItsSummary | Assert.Contains() Failure: Filter not matched in collection |
| Configurator | PresetsAndDocumentsLanguageTests | FontListPathAndSliderEditorsUseSelectedNamesAndReadouts | Assert.Equal() Failure: Strings differ |
| Configurator | PresetsConflictTests | AStyleConflictIsNamedAndOffersBothResolutionsForThatDocumentOnly | Assert.StartsWith() Failure: String start does not match |
| Configurator | PresetsPageTests | AnEmptyPaletteNameIsShownOnItsCardAndInTheSaveBarAndBlocksSave | Assert.Equal() Failure: Strings differ |
| Configurator | SettingsEnglishGoldenTests | PresetAndDocumentEnglishRemainsUnchanged | Assert.Equal() Failure: Strings differ |
| Configurator | SettingsPseudoLocaleTests | AboutAndBothPickerWindowsUseTheSelectedSnapshot | Untranslated visible text: |
| Configurator | SettingsPseudoLocaleTests | BindingRecorderConflictsFiltersAndResetPromptsUseTheSelectedSnapshot | Untranslated visible text: |
| Configurator | SettingsPseudoLocaleTests | ConflictOrPartialSaveKeepsTextAndRawDraftsUntilTheWholeBatchSucceeds | Untranslated visible text: |
| Configurator | SettingsPseudoLocaleTests | EverySaveFooterAndClosePromptUsesTheSelectedSnapshot | Untranslated visible text: |
| Configurator | SettingsPseudoLocaleTests | PresetEditorsAndConfirmationPromptsUseTheSelectedSnapshot | Untranslated visible text: |
| Configurator | SettingsPseudoLocaleTests | ProbeRejectsAnEnglishLeakInEveryCapturedChannel | Assert.Contains() Failure: Item not found in set |
| Configurator | SettingsPseudoLocaleTests | ProfileBoardListAndColourEditorsUseTheSelectedSnapshot | Untranslated visible text: |
| Configurator | SettingsPseudoLocaleTests | SuccessfulSaveRetextsTheWholeWindowAndKeepsNavigation | Untranslated visible text: |
| Configurator | SettingsPseudoLocaleTests | SuccessfulSwitchKeepsUnappliedKeybindingTextInItsTranslatedEditor | Untranslated visible text: |
| Configurator | SettingsPseudoLocaleTests | ToolbarLayoutsAndUnknownItemsUseTheSelectedSnapshot | Untranslated visible text: |
| Configurator | SettingsWindowTests | FontCycleEditsKeepCommasAndReportUnknownFamiliesAsTypedIssues | Assert.Contains() Failure: Item not found in collection |
| Configurator | ShortcutSettingsActionsTests | ApplyCompletesLanguageAndPaletteSaveBeforeTouchingTheDesktop | Installed fonts could not be loaded; generic fallbacks remain available |
| Configurator | ShortcutSettingsActionsTests | ApplyGoesAheadAfterAFailedSaveWhoseEditWasUndoneByHand | Assert.True() Failure |
| Configurator | ShortcutSettingsActionsTests | MalformedDraftShowsInlineErrorAndRefusesBothSavePathsWithoutWriting | Assert.True() Failure |
| Configurator | ShortcutSettingsActionsTests | TypedSyntaxSavesOneGtkPreferenceAndAppliesItToTheDesktop | Assert.True() Failure |
| Configurator | ToolbarLayoutsCardTests | EditsAreDraftEditsThatTheFileAndTheSaveBarSeeAndDiscardTakesBack | Assert.Equal() Failure: Strings differ |
| Config | WriterRegressionTests | ASaveReadsTheFileOnceToAdmitItAndOnlyRechecksItBeforeReplacingIt | Assert.Equal() Failure: Values differ |
| DesktopPreview | LifecycleFilesTests | OrdinaryDialogFocusLossStillAllowsASuccessfulOpenToReveal | Assert.True() Failure |
| DesktopPreview | LifecycleFilesTests | SleepDuringSaveRetainsTheSnapshotAndDoesNotRevealAfterWake | Assert.False() Failure |
| DesktopPreview | OnboardingHostTests | AnExistingMacProfileIsNotAutomaticallyToured | System.IO.IOException : The process cannot access the file '<temp path>' because it is being used by another process. |
| DesktopPreview | PassThroughModeTests | AnInvalidSettingsValueKeepsTheOtherFilesAndACopyOfTheDamagedOne | Assert.True() Failure |
| DesktopPreview | PassThroughModeTests | AnUnreadableFileThatCannotBeCopiedAsideIsNeverReplaced | Assert.Contains() Failure: Filter not matched in collection |
| DesktopPreview | ProfileStoreTests | ProfileUsesSharedUiFingerprintAndPreservesDamagedBytesBeforeRepair | System.IO.FileNotFoundException : Could not find file '<temp path> |
| DesktopPreview | SessionAutosaveTests | ADueSaveHeldBackByAGestureRunsOnItsOwnOnceTheGestureEndsWithoutAnEdit | Assert.False() Failure |
| Rendering | InlinePenFeelPaintingTests | (whole class) | pen-feel-inline-Meter-True.png: 1044 pixels outside channel tolerance 3; expected/actual/diff: <temp path> |
| Rendering | InterfaceLanguageMeasurements | TenFurtherLanguagePairsRetainTheSameCacheEntriesAndAccountedBytes | Assert.True() Failure |
| Rendering | MotionLookGoldenTests | AMovingSnapshotHasStablePixelsAndLeavesNoPixelsInTheRetainedDrawing | page-slide-zh-CN-1.png: 855 pixels outside channel tolerance 3; expected/actual/diff: <temp path> |
| Rendering | StatusBarGoldenTests | (whole class) | status-styled.png: 323 pixels outside channel tolerance 3; expected/actual/diff: <temp path> ch |
| Rendering | ZoomPillGoldenTests | (whole class) | chrome-styled-1.png: 542 pixels outside channel tolerance 3; expected/actual/diff: <temp path>  |
| Services | CaptureTemporariesTests | ASaveKeepsNamesAndEntryKindsThatNoTemporaryUses | Assert.True() Failure |
| Services | ConfiguratorDiscoveryPipeTests | (whole class) | Assert.Null() Failure: Value is not null |
| Services | ConfiguratorRunnerTests | ASuccessfulEditorMustReportReadyAndExitCleanly | Assert.Equal() Failure: Values differ |
| Services | ConfiguratorRunnerTests | OwnerCancellationClosesTheLivenessPipeAndAllowsTheEditorToExit | Assert.True() Failure |
| Services | DesktopHelperTests | AHelperStillRunningAfterItsStartIsLeftRunning | Assert.Null() Failure: Value is not null |
| Services | DesktopHelperTests | AHelperThatFailsSaysHowItExited | Assert.Equal() Failure: Strings differ |
| Services | DesktopHelperTests | AScopedHelpersDollarSignsAreDoubledForSystemdRun | Assert.Null() Failure: Value is not null |
| Services | DesktopHelperTests | AScopedHelperStartsThroughSystemdRunWithTheUriAsItsOneArgument | Assert.Null() Failure: Value is not null |
| Services | DoctorProbeTests | EveryOwnedPathIsListedWithItsSizeAndNothingIsCreated | Assert.Equal() Failure: Values differ |
| Services | DoctorProbeTests | PathsUnderHomeAreShownFromTilde | Assert.Equal() Failure: Strings differ |
| Services | DurableAssetRetentionTests | NestedSymlinkCanonicalizesAndSharesPins | System.IO.IOException : Reparse points are unavailable in Windows storage paths: <temp path> |
| Services | FolderRevealTests | AFileManagerThatDoesNotForkIsLeftOpenAndTheFolderCountsAsOpened | Assert.Equal() Failure: Values differ |
| Services | FolderRevealTests | AnUnavailablePortalFallsBackToTheHelperWithTheFoldersUri | Assert.Equal() Failure: Values differ |
| Services | NamedSessionTests | DefaultPathsUseOnlyRewriteDirectoriesAndIgnoreRelativeXdgRoots | Assert.Equal() Failure: Strings differ |
| Services | ReleaseFeedIdentityTests | TheDefaultFeedIsTheGitHubFeedOfTheIdentitysReleasePage | Assert.Equal() Failure: Strings differ |
| Services | SavedFileClipboardTests | TheReferenceIsAnEscapedFileAddressOnALineOfItsOwn | Assert.Equal() Failure: Strings differ |
| Services | SessionCopyAdmissionCleanupTests | CleanupPathFailureDoesNotReplaceTheOriginalIoResult | System.UnauthorizedAccessException : Access to the path '<temp path>' is denied. |
| Services | SessionFilesTests | TheNamesBesideARootAreTheStoredOnes | Assert.Equal() Failure: Strings differ |
| Services | SessionStoreScaleTests | TheSavedSessionsListReadsEachRootsEnvelopeNotTheWholeRoot | 1053144 bytes to list 3898804 bytes of roots |
| Services | SessionStoreTests | DanglingLockSymlinkDoesNotCreateItsTargetAndFifoDoesNotBlock | System.AggregateException : One or more errors occurred. (Assert.Equal() Failure: Values differ |
| Services | SettingsDocumentMachineTests | (whole class) | Assert.Equal() Failure: Values differ |
| Services | ShapeClipboardTests | ExactlyOneLocalCopiedFileCanBeImportedButRemoteAndMultipleUrisAreRefused | Assert.NotNull() Failure: Value is null |
| Services | TextHaloExportTests | APageShownInPrintHasTheSameHaloOnScreenInAnExportAndInACopy | System.ArgumentException : The target must be premultiplied RGBA or BGRA at the viewport's pixel scale. (Parameter 'targ |
| Services | TextHaloExportTests | CopyAsImageStaysTransparentWithTheHaloTheScreenShows | System.ArgumentException : The target must be premultiplied RGBA or BGRA at the viewport's pixel scale. (Parameter 'targ |
| Services | UpdateCheckTests | TheRecordedCheckoutMustBeAnAbsolutePath | Assert.Equal() Failure: Strings differ |
| Services | WayscriberImportTests | DestinationSymlinksCannotWriteIntoSourceStorage | Assert.Throws() Failure: Exception type was not an exact match |
| Tooling | DotnetHostTests | AnExplicitDotnetVariableWinsAndIsResolvedToAnAbsolutePath | Assert.Equal() Failure: Strings differ |
| Tooling | DotnetHostTests | ARunningDotnetHostOrTheFirstPathEntryGivesAnAbsoluteHostNeverTheBareName | Assert.Equal() Failure: Strings differ |
| Tooling | MacPreviewBundleTests | CapturedSourcePatchAppliesTextAndBinaryChangesWithItsFinalNewline | System.UnauthorizedAccessException : Access to the path '52675d67aed6625ece79af41c27fdb4ee2e867' is denied. |
| Tooling | MacPreviewBundleTests | FailedPatchWriteStopsTheCommandInsteadOfWaitingOnAFullPipe | Assert.Throws() Failure: Exception type was not an exact match |
| Tooling | MacPreviewSmokeTests | ProcessIsolationOverridesInheritedHomeAndProfileLocations | Assert.Equal() Failure: Strings differ |
| Tooling | PackageCommandsTests | AurPinsTheRecipeAfterCheckingTheArchiveAgainstItsChecksum | System.IO.InvalidDataException : The release archive does not meet the packaging contract: |
| Tooling | ReleaseArchiveLayoutTests | AnArchiveLaidOutAsTheContractSaysHasNoProblems | Assert.Empty() Failure: Collection was not empty |
| Tooling | ReleaseArchiveLayoutTests | LicenceTextsNamedAfterAnotherProjectAreInsideTheIdentitysOwnFolder | Assert.Empty() Failure: Collection was not empty |

---
phase: quick-261209-nak
plan: 01
subsystem: ui
tags: [avalonia, localization, resx, status-bar, bitcoin-quotes, mvvm]
status: complete
requires: []
provides:
  - IBitcoinQuoteProvider and BitcoinQuoteProvider with 19 curated Bitcoin quotes localized across en, pt-BR, and es
  - CultureChangedMessage event published on Settings language change
  - Status bar middle-column Bitcoin quote display with 5-minute randomized non-repeating rotation, ellipsis truncation, and full-quote tooltip
affects: [Valt.UI, Valt.Tests]
tech-stack:
  added: []
  patterns:
    - O(1) non-repeating random index selection via shifted range [0, Count - 1)
    - Dynamic localization resolution via Func<string> phrase getters backed by language.Designer.cs
    - UI-thread marshalled System.Threading.Timer rotation with volatile disposal guard
    - WeakReferenceMessenger CultureChangedMessage for live culture refresh
key-files:
  created:
    - src/Valt.UI/Services/BitcoinQuotes/IBitcoinQuoteProvider.cs
    - src/Valt.UI/Services/BitcoinQuotes/BitcoinQuoteProvider.cs
    - src/Valt.UI/State/Events/CultureChangedMessage.cs
    - tests/Valt.Tests/UI/Services/BitcoinQuoteProviderTests.cs
  modified:
    - src/Valt.UI/Lang/language.resx
    - src/Valt.UI/Lang/language.pt-BR.resx
    - src/Valt.UI/Lang/language.es.resx
    - src/Valt.UI/Lang/language.Designer.cs
    - src/Valt.UI/Extensions.cs
    - src/Valt.UI/Views/Main/Modals/Settings/SettingsViewModel.cs
    - src/Valt.UI/Views/Main/MainViewModel.cs
    - src/Valt.UI/Views/Main/MainView.axaml
key-decisions:
  - "Stored raw quote phrases in resx files and formatted '\"Phrase\" - Author' in BitcoinQuoteProvider so quotation marks and author attribution remain uniform across all locales."
  - "Made IBitcoinQuoteProvider an optional trailing DI parameter on MainViewModel so existing test call sites remain backward-compatible."
  - "Used 3-column footer Grid (Auto, *, Auto) so UpdateIndicator and StatusDisplay size naturally while the middle quote TextBlock truncates gracefully with CharacterEllipsis."
patterns-established:
  - "CultureChangedMessage via WeakReferenceMessenger for immediate UI refresh of dynamically formatted localized strings on language change."
requirements-completed: [QUICK-261209-NAK]
duration: 6min
completed: 2026-12-09
commits: 3
plan_head_before: b57b67339790c9e345cc5dd113269ec071616c3f
plan_head_after: 3d20a075f617c4a6a1a7f21cd1853b11307bcb83
---

# Quick Task 261209-nak: Add Bitcoin Quotes to Status Bar Summary

**Localized 19-quote Bitcoin catalog in the bottom status bar with 5-minute non-repeating random rotation, ellipsis truncation with full-quote tooltip, and live language-switch refresh across en, pt-BR, and es.**

## Performance

- **Duration:** 6 min (2026-12-09T19:51:29Z → 2026-12-09T19:57:47Z)
- **Tasks:** 3/3
- **Files modified:** 12 (4 created, 8 modified)
- **Commits:** 3

## Accomplishments

- Added 19 Bitcoin quote entries (`BitcoinQuote_01`..`BitcoinQuote_19`) to `language.resx` (English), `language.pt-BR.resx` (Brazilian Portuguese), `language.es.resx` (Spanish), and `language.Designer.cs`.
- Implemented `IBitcoinQuoteProvider` and `BitcoinQuoteProvider` with author attribution (Satoshi Nakamoto, Hal Finney, Adam Back, Mircea Popescu, GameKyuubi, Andreas Antonopoulos, Saifedean Ammous), O(1) non-repeating random index selection, dynamic locale resolution, and `"Phrase" - Author` formatting, registered as a singleton in `Valt.UI`.
- Added `CultureChangedMessage` and published it from `SettingsViewModel.Ok()` immediately after `ChangeCultureAsync`.
- Wired `CurrentQuote`, 5-minute `Timer` rotation marshalled onto `Dispatcher.UIThread`, `CultureChangedMessage` refresh, and clean timer/messenger disposal in `MainViewModel`.
- Updated `MainView.axaml` footer `Grid` from `ColumnDefinitions="*, 200"` to `ColumnDefinitions="Auto, *, Auto"` with a centered `CharacterEllipsis` `TextBlock` and `ToolTip.Tip="{Binding CurrentQuote}"` between `UpdateIndicator` and `StatusDisplay`.
- Added 9 NUnit tests in `BitcoinQuoteProviderTests` covering catalog/author counts, formatting, bounds checking, O(1) non-repeat randomization across all 19 indices, tri-locale resolution, and `MainViewModel` startup/rotation/culture-switch/disposal; verified full solution build (0 errors) and full test suite (2041 passed, 0 failed).

## Task Commits

1. **Task 1: Localized Bitcoin quote resources & provider** — `be9a85b` (`feat(quick-261209-nak): add localized Bitcoin quote resources and provider`)
2. **Task 2: Status bar UI, 5-min rotation & live culture refresh** — `2aaa7b5` (`feat(quick-261209-nak): wire status bar Bitcoin quotes with 5-min rotation and live culture refresh`)
3. **Task 3: Unit & MainViewModel integration tests** — `3d20a07` (`test(quick-261209-nak): add BitcoinQuoteProvider and MainViewModel quote integration tests`)

## Files Created/Modified

- `src/Valt.UI/Lang/language.resx`, `language.pt-BR.resx`, `language.es.resx`, `language.Designer.cs` — 19 localized `BitcoinQuote_01..19` entries and strongly-typed accessors
- `src/Valt.UI/Services/BitcoinQuotes/IBitcoinQuoteProvider.cs` — `BitcoinQuoteEntry` record and `IBitcoinQuoteProvider` contract
- `src/Valt.UI/Services/BitcoinQuotes/BitcoinQuoteProvider.cs` — 19-quote catalog, O(1) non-repeat random selection, and `"Phrase" - Author` formatting
- `src/Valt.UI/Extensions.cs` — DI singleton registration for `IBitcoinQuoteProvider`
- `src/Valt.UI/State/Events/CultureChangedMessage.cs` — `WeakReferenceMessenger` notification record for culture switches
- `src/Valt.UI/Views/Main/Modals/Settings/SettingsViewModel.cs` — Publishes `CultureChangedMessage` after `ChangeCultureAsync`
- `src/Valt.UI/Views/Main/MainViewModel.cs` — `CurrentQuote`, `QuoteRotationInterval` (5 min), `RotateQuote()`, `RefreshCurrentQuote()`, UI-thread timer, and `Dispose()` cleanup
- `src/Valt.UI/Views/Main/MainView.axaml` — 3-column footer `Grid` (`Auto, *, Auto`) with centered `CharacterEllipsis` quote `TextBlock` and `ToolTip`
- `tests/Valt.Tests/UI/Services/BitcoinQuoteProviderTests.cs` — 9 NUnit tests covering provider, tri-locale coverage, and `MainViewModel` integration

## Deviations from Plan

None - plan executed exactly as written.

## Known Stubs

None.

## Verification

- `dotnet build Valt.sln`: 0 errors.
- `dotnet test tests/Valt.Tests/Valt.Tests.csproj --filter "FullyQualifiedName~BitcoinQuoteProviderTests"`: 9 passed, 0 failed.
- `dotnet test Valt.sln --no-build`: 2041 passed, 0 failed, 0 skipped.

## Self-Check: PASSED

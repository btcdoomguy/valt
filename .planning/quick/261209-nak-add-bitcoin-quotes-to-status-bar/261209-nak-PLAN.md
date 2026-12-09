---
phase: quick-261209-nak
plan: 01
type: execute
wave: 1
depends_on: []
files_modified:
  - src/Valt.UI/Lang/language.resx
  - src/Valt.UI/Lang/language.pt-BR.resx
  - src/Valt.UI/Lang/language.es.resx
  - src/Valt.UI/Lang/language.Designer.cs
  - src/Valt.UI/Services/BitcoinQuotes/IBitcoinQuoteProvider.cs
  - src/Valt.UI/Services/BitcoinQuotes/BitcoinQuoteProvider.cs
  - src/Valt.UI/State/Events/CultureChangedMessage.cs
  - src/Valt.UI/Extensions.cs
  - src/Valt.UI/Views/Main/Modals/Settings/SettingsViewModel.cs
  - src/Valt.UI/Views/Main/MainViewModel.cs
  - src/Valt.UI/Views/Main/MainView.axaml
  - tests/Valt.Tests/UI/Services/BitcoinQuoteProviderTests.cs
autonomous: true
requirements: [QUICK-261209-NAK]

must_haves:
  truths:
    - "The bottom status bar displays a localized Bitcoin quote in the empty middle section formatted as '\"Phrase\" - Author' without pushing or overlapping the left UpdateIndicator or right StatusDisplay button"
    - "All 19 initial Bitcoin quotes have localized entries in language.resx (English), language.pt-BR.resx (Brazilian Portuguese), and language.es.resx (Spanish) with matching strongly-typed properties in language.Designer.cs"
    - "Quotes rotate automatically every 5 minutes in randomized order without immediately repeating the currently displayed quote"
    - "Long quotes truncate gracefully with CharacterEllipsis and expose the full formatted quote and author via ToolTip"
    - "Changing the application language in Settings immediately refreshes the currently displayed status bar quote into the newly selected culture"
  artifacts:
    - path: "src/Valt.UI/Services/BitcoinQuotes/IBitcoinQuoteProvider.cs"
      provides: "Quote catalog contract with Count, Quotes, PickNextIndex(int? previousIndex), and FormatQuote(int index)"
    - path: "src/Valt.UI/Services/BitcoinQuotes/BitcoinQuoteProvider.cs"
      provides: "19-quote localized catalog, no-immediate-repeat random selection, and '\"Phrase\" - Author' formatter"
    - path: "src/Valt.UI/State/Events/CultureChangedMessage.cs"
      provides: "WeakReferenceMessenger notification sent when SettingsViewModel updates app culture"
    - path: "src/Valt.UI/Views/Main/MainViewModel.cs"
      provides: "CurrentQuote observable property, 5-minute rotation Timer with UI-thread marshalling, CultureChangedMessage handler, and timer disposal"
    - path: "src/Valt.UI/Views/Main/MainView.axaml"
      provides: "3-column footer Grid (Auto, *, Auto) with centered CharacterEllipsis quote TextBlock and ToolTip"
    - path: "tests/Valt.Tests/UI/Services/BitcoinQuoteProviderTests.cs"
      provides: "Unit tests covering all 19 quotes, formatting, randomization/no-immediate-repeat, tri-locale coverage, and MainViewModel rotation/culture-switch/disposal"
  key_links:
    - from: "src/Valt.UI/Services/BitcoinQuotes/BitcoinQuoteProvider.cs"
      to: "src/Valt.UI/Lang/language.Designer.cs"
      via: "Func<string> phrase getters reading language.BitcoinQuote_01..19 dynamically on each FormatQuote call"
    - from: "src/Valt.UI/Views/Main/Modals/Settings/SettingsViewModel.cs"
      to: "src/Valt.UI/Views/Main/MainViewModel.cs"
      via: "WeakReferenceMessenger.Default.Send(new CultureChangedMessage(CurrentCulture)) triggering RefreshCurrentQuote()"
    - from: "src/Valt.UI/Views/Main/MainView.axaml"
      to: "src/Valt.UI/Views/Main/MainViewModel.cs"
      via: "Compiled binding Text='{Binding CurrentQuote}' and ToolTip.Tip='{Binding CurrentQuote}'"
---

<objective>
Add famous Bitcoin quotes to the middle section of the bottom status bar, rotating randomly every 5 minutes without immediate repeat, localized across all supported languages (English, Brazilian Portuguese, Spanish), with graceful ellipsis truncation, full-quote tooltip, and live language-switch updates.

Purpose: Enrich the empty middle area of the footer status bar with curated, localized Bitcoin quotes while preserving clean layout boundaries and full testability.
Output: Localized `.resx` + `language.Designer.cs` entries, `IBitcoinQuoteProvider` / `BitcoinQuoteProvider`, `CultureChangedMessage`, `MainViewModel` + `MainView.axaml` status bar integration, and NUnit test coverage.
</objective>

<execution_context>
@~/.gemini/antigravity/gsd-core/workflows/execute-plan.md
@~/.gemini/antigravity/gsd-core/templates/summary.md
</execution_context>

<context>
@src/Valt.UI/Views/Main/MainView.axaml
@src/Valt.UI/Views/Main/MainViewModel.cs
@src/Valt.UI/Views/Main/Modals/Settings/SettingsViewModel.cs
@src/Valt.UI/Services/LocalStorage/LocalStorageService.cs
@src/Valt.UI/Extensions.cs
@src/Valt.UI/Lang/language.resx
@src/Valt.UI/Lang/language.pt-BR.resx
@src/Valt.UI/Lang/language.es.resx
@src/Valt.UI/Lang/language.Designer.cs
@tests/Valt.Tests/UI/ViewModels/MainViewModelModalCommandTests.cs
</context>

<tasks>

<task type="auto">
  <name>Task 1: Add localized Bitcoin quote resources (en, pt-BR, es) and implement IBitcoinQuoteProvider</name>
  <files>
    src/Valt.UI/Lang/language.resx
    src/Valt.UI/Lang/language.pt-BR.resx
    src/Valt.UI/Lang/language.es.resx
    src/Valt.UI/Lang/language.Designer.cs
    src/Valt.UI/Services/BitcoinQuotes/IBitcoinQuoteProvider.cs
    src/Valt.UI/Services/BitcoinQuotes/BitcoinQuoteProvider.cs
    src/Valt.UI/Extensions.cs
  </files>
  <action>
    1. Append 19 new `<data name="BitcoinQuote_01" xml:space="preserve">` through `<data name="BitcoinQuote_19" xml:space="preserve">` entries before `</root>` in all three localization files. Store only the raw phrase text (without surrounding double quotes or author suffix; the provider formats `"Phrase" - Author` consistently):
       - `src/Valt.UI/Lang/language.resx` (English, verbatim):
         - `BitcoinQuote_01`: If you don't believe me or don't get it, I don't have time to try to convince you, sorry.
         - `BitcoinQuote_02`: The root problem with conventional currency is all the trust that's required to make it work.
         - `BitcoinQuote_03`: Lost coins only make everyone else's coins worth slightly more. Think of it as a donation to everyone.
         - `BitcoinQuote_04`: The Times 03/Jan/2009 Chancellor on brink of second bailout for banks
         - `BitcoinQuote_05`: Running bitcoin.
         - `BitcoinQuote_06`: Bitcoin seems to be a very promising idea. I like the idea of basing security on the assumption that the CPU power of honest participants outweighs that of the attacker.
         - `BitcoinQuote_07`: I see Bitcoin as ultimately becoming a reserve currency for banks, playing much the same role as gold did in the early days of banking.
         - `BitcoinQuote_08`: For Bitcoin to succeed and become secure, bitcoins must become vastly more expensive.
         - `BitcoinQuote_09`: Gold is Stone Age tech. Bitcoin is gold for the next millennia.
         - `BitcoinQuote_10`: Bitcoin talks, fiat bullshit walks.
         - `BitcoinQuote_11`: One Bitcoin is one Bitcoin.
         - `BitcoinQuote_12`: Bitcoin time is moving faster than Internet time.
         - `BitcoinQuote_13`: Bitcoin is the most conservative thing since at least Queen Victoria, if not outright Jesus. Bitcoin makes so-called ‘progressive’ tax schemes unworkable. Bitcoin makes any sort of public welfare untenable.
         - `BitcoinQuote_14`: Bitcoin is not here for you to opine about it. Bitcoin is here to profoundly and oft times painfully change your life. Whether you agree or not, whether you give permission or not... Nobody asked you.
         - `BitcoinQuote_15`: Bitcoin is fate. It operates completely outside of any human agency.
         - `BitcoinQuote_16`: I AM HODLING
         - `BitcoinQuote_17`: Not your keys, not your coins.
         - `BitcoinQuote_18`: A money that is easy to produce is no money at all, and easy money does not make a society richer; on the contrary, it makes it poorer.
         - `BitcoinQuote_19`: History shows it is not possible to insulate yourself from the consequences of others holding money that is harder than yours.
       - `src/Valt.UI/Lang/language.pt-BR.resx` (idiomatic Brazilian Portuguese translations of all 19 phrases, keeping iconic terms like Bitcoin and HODL recognizable, e.g., `BitcoinQuote_04`: "The Times 03/Jan/2009 Chanceler à beira do segundo resgate aos bancos", `BitcoinQuote_05`: "Rodando bitcoin.", `BitcoinQuote_11`: "Um Bitcoin é um Bitcoin.", `BitcoinQuote_16`: "EU ESTOU FAZENDO HODL", `BitcoinQuote_17`: "Nem suas chaves, nem suas moedas.").
       - `src/Valt.UI/Lang/language.es.resx` (idiomatic Spanish translations of all 19 phrases, keeping iconic terms like Bitcoin and HODL recognizable, e.g., `BitcoinQuote_04`: "The Times 03/Ene/2009 Canciller al borde del segundo rescate a los bancos", `BitcoinQuote_05`: "Ejecutando bitcoin.", `BitcoinQuote_11`: "Un Bitcoin es un Bitcoin.", `BitcoinQuote_16`: "ESTOY HACIENDO HODL", `BitcoinQuote_17`: "Sin tus llaves, no son tus monedas.").
    2. Add the corresponding 19 strongly-typed `public static string BitcoinQuote_01` through `BitcoinQuote_19` properties to `src/Valt.UI/Lang/language.Designer.cs` following the exact existing `ResourceManager.GetString("BitcoinQuote_NN", resourceCulture)` pattern (note: `PublicResXFileCodeGenerator` does not run during `dotnet build` on Linux, so updating `language.Designer.cs` is required).
    3. Create `src/Valt.UI/Services/BitcoinQuotes/IBitcoinQuoteProvider.cs` defining:
       - `public sealed record BitcoinQuoteEntry(string ResourceKey, Func<string> GetPhrase, string Author);`
       - `public interface IBitcoinQuoteProvider` with `int Count { get; }`, `IReadOnlyList<BitcoinQuoteEntry> Quotes { get; }`, `int PickNextIndex(int? previousIndex = null)`, and `string FormatQuote(int index)`.
    4. Create `src/Valt.UI/Services/BitcoinQuotes/BitcoinQuoteProvider.cs` implementing `IBitcoinQuoteProvider`:
       - Accepts optional `Func<int, int>? randomNext = null` (defaulting to `Random.Shared.Next`) for deterministic testing.
       - Populates all 19 `BitcoinQuoteEntry` items mapped to their exact authors:
         - 01-04: `Satoshi Nakamoto`
         - 05-08: `Hal Finney`
         - 09-12: `Adam Back`
         - 13-15: `Mircea Popescu`
         - 16: `GameKyuubi`
         - 17: `Andreas Antonopoulos`
         - 18-19: `Saifedean Ammous`
       - Each entry's `GetPhrase` delegate returns the corresponding `language.BitcoinQuote_NN` property so `FormatQuote(index)` always resolves the active `language.Culture` dynamically.
       - `PickNextIndex(int? previousIndex = null)`: when `Count <= 1` return `0`; when `previousIndex` is within `[0, Count)`, draw `candidate = _randomNext(Count - 1)` and return `candidate >= previousIndex.Value ? candidate + 1 : candidate` (guarantees uniform non-repeating selection in O(1) with no retry loop); otherwise return `_randomNext(Count)`.
       - `FormatQuote(int index)`: validates index bounds via `ArgumentOutOfRangeException.ThrowIfNegative` / `ThrowIfGreaterThanOrEqual`, reads `entry.GetPhrase()`, and returns `$"\"{phrase}\" - {entry.Author}"`.
    5. Register `services.AddSingleton<IBitcoinQuoteProvider, BitcoinQuoteProvider>();` in `src/Valt.UI/Extensions.cs` inside `AddValtUI`.
  </action>
  <verify>
    <automated>dotnet build src/Valt.UI/Valt.UI.csproj --no-restore</automated>
  </verify>
  <done>All 19 quote keys exist in language.resx, language.pt-BR.resx, language.es.resx, and language.Designer.cs; IBitcoinQuoteProvider and BitcoinQuoteProvider compile cleanly and are registered in DI.</done>
</task>

<task type="auto">
  <name>Task 2: Wire 5-minute quote rotation, live language refresh, and status bar UI in MainViewModel and MainView</name>
  <files>
    src/Valt.UI/State/Events/CultureChangedMessage.cs
    src/Valt.UI/Views/Main/Modals/Settings/SettingsViewModel.cs
    src/Valt.UI/Views/Main/MainViewModel.cs
    src/Valt.UI/Views/Main/MainView.axaml
  </files>
  <action>
    1. Create `src/Valt.UI/State/Events/CultureChangedMessage.cs` with `public sealed record CultureChangedMessage(string Culture);` in namespace `Valt.UI.State.Events`.
    2. In `src/Valt.UI/Views/Main/Modals/Settings/SettingsViewModel.cs` inside `Ok()`, immediately after `await _localStorageService.ChangeCultureAsync(CurrentCulture);`, publish `WeakReferenceMessenger.Default.Send(new CultureChangedMessage(CurrentCulture));` so listeners (including `MainViewModel`) refresh localized dynamic strings immediately upon language switch.
    3. Update `src/Valt.UI/Views/Main/MainViewModel.cs`:
       - Add `public static readonly TimeSpan QuoteRotationInterval = TimeSpan.FromMinutes(5);`.
       - Add fields: `private readonly IBitcoinQuoteProvider _bitcoinQuoteProvider;`, `private Timer? _quoteRotationTimer;`, `private int _currentQuoteIndex = -1;`, and `private volatile bool _disposed;`.
       - Add `[ObservableProperty] private string _currentQuote = string.Empty;`.
       - In the parameterless design-time constructor `MainViewModel()`, initialize `_bitcoinQuoteProvider = new BitcoinQuoteProvider();`, `_currentQuoteIndex = 0;`, and `CurrentQuote = _bitcoinQuoteProvider.FormatQuote(0);` (do not start a timer in design-time mode).
       - In the DI constructor, add optional trailing parameter `IBitcoinQuoteProvider? bitcoinQuoteProvider = null` (so existing test call sites remain backward-compatible while DI injects the singleton). Assign `_bitcoinQuoteProvider = bitcoinQuoteProvider ?? new BitcoinQuoteProvider();`.
       - Call `RotateQuote();` immediately in the DI constructor so a randomized quote is visible on startup.
       - Start `_quoteRotationTimer = new Timer(_ => OnQuoteRotationTick(), null, QuoteRotationInterval, QuoteRotationInterval);`.
       - Implement `OnQuoteRotationTick()`: if `_disposed`, return; post `RotateQuote` onto `Dispatcher.UIThread.Post(() => { if (!_disposed) RotateQuote(); })` to keep property updates and ToolTip bindings strictly on the Avalonia UI thread.
       - Add `public void RotateQuote()`: picks `_currentQuoteIndex = _bitcoinQuoteProvider.PickNextIndex(_currentQuoteIndex >= 0 ? _currentQuoteIndex : null);` and sets `CurrentQuote = _bitcoinQuoteProvider.FormatQuote(_currentQuoteIndex);`.
       - Add `public void RefreshCurrentQuote()`: if `_currentQuoteIndex >= 0`, re-evaluates `CurrentQuote = _bitcoinQuoteProvider.FormatQuote(_currentQuoteIndex);` without changing the quote index.
       - Register `WeakReferenceMessenger.Default.Register<CultureChangedMessage>(this, (recipient, message) => RefreshCurrentQuote());` in the DI constructor.
       - In `Dispose()`: set `_disposed = true;`, call `_quoteRotationTimer?.Dispose();`, and set `_quoteRotationTimer = null;`.
    4. Update the Footer Bar in `src/Valt.UI/Views/Main/MainView.axaml` (lines 476-496):
       - Change the footer `<Grid Classes="footer" ColumnDefinitions="*, 200">` to `ColumnDefinitions="Auto, *, Auto"` so Column 0 sizes naturally to `UpdateIndicator`, Column 1 takes all remaining middle space, and Column 2 sizes naturally to the `StatusDisplay` button without either side ever being pushed or clipped.
       - Keep `<userControls1:UpdateIndicator Grid.Column="0" ... />` on the left.
       - Add a `<TextBlock Grid.Column="1" ... />` in the middle column with:
         - `Text="{Binding CurrentQuote}"`
         - `ToolTip.Tip="{Binding CurrentQuote}"`
         - `FontSize="11"`
         - `Foreground="{DynamicResource Text300Brush}"`
         - `TextTrimming="CharacterEllipsis"`
         - `TextWrapping="NoWrap"`
         - `TextAlignment="Center"`
         - `HorizontalAlignment="Stretch"`
         - `VerticalAlignment="Center"`
         - `Margin="16, 0"`
       - Move the status `<Button>` to `Grid.Column="2"`, preserving all existing properties (`Classes="transparent link"`, `FontSize="12"`, `HorizontalAlignment="Right"`, `VerticalAlignment="Center"`, `Margin="0, 0, 5, 0"`, `Command="{Binding OpenStatusDisplayCommand}"`, `Content="{Binding StatusDisplay}"`).
  </action>
  <verify>
    <automated>dotnet build Valt.sln</automated>
  </verify>
  <done>Footer status bar renders the centered, ellipsis-trimmed quote with full-text tooltip between UpdateIndicator and StatusDisplay; MainViewModel initializes a random quote, rotates every 5 minutes on the UI thread, refreshes on CultureChangedMessage, and disposes its timer cleanly.</done>
</task>

<task type="auto" tdd="true">
  <name>Task 3: Add unit tests for BitcoinQuoteProvider localization, randomization, formatting, and MainViewModel integration</name>
  <files>
    tests/Valt.Tests/UI/Services/BitcoinQuoteProviderTests.cs
  </files>
  <behavior>
    - Test 1: Provider contains exactly 19 quotes with expected author counts (4 Satoshi Nakamoto, 4 Hal Finney, 4 Adam Back, 3 Mircea Popescu, 1 GameKyuubi, 1 Andreas Antonopoulos, 2 Saifedean Ammous).
    - Test 2: FormatQuote(index) formats every entry as `"Phrase" - Author` and throws ArgumentOutOfRangeException for negative or out-of-range indices.
    - Test 3: PickNextIndex never returns previousIndex across all 19 indices and deterministic RNG inputs, and returns valid indices in `[0, Count)`.
    - Test 4: Every quote resolves to a non-null, non-empty localized string in `en-US`, `pt-BR`, and `es`, with pt-BR and es translations distinct from English for translated quotes (restoring `language.Culture` in `finally`).
    - Test 5: MainViewModel initializes `CurrentQuote` on construction, `RotateQuote()` changes to a non-repeating formatted quote, `CultureChangedMessage` refreshes `CurrentQuote` to the new culture while keeping the same quote index/author, `QuoteRotationInterval` is 5 minutes, and `Dispose()` cleanly disposes without throwing.
  </behavior>
  <action>
    Create `tests/Valt.Tests/UI/Services/BitcoinQuoteProviderTests.cs` using NUnit and NSubstitute (following `MainViewModelModalCommandTests.cs` and `PriceHistoryViewModelTests.cs` conventions):
    - Cover `BitcoinQuoteProvider` catalog count, author attribution, `"Phrase" - Author` formatting, bounds checking, deterministic `PickNextIndex` non-repeat guarantee across every `previousIndex` from `0` to `18`, and tri-locale (`en-US`, `pt-BR`, `es`) resolution via `language.Culture` (always restoring previous `language.Culture` in a `try/finally` block).
    - Cover `MainViewModel` integration using a deterministic `BitcoinQuoteProvider` injected into `MainViewModel`: verify initial `CurrentQuote` is populated, `RotateQuote()` advances without immediate repeat, sending `CultureChangedMessage` via `WeakReferenceMessenger.Default` after switching `language.Culture` from `en-US` to `pt-BR` updates `CurrentQuote` immediately to the Portuguese translation of the same quote, `MainViewModel.QuoteRotationInterval` equals `TimeSpan.FromMinutes(5)`, and `Dispose()` unregisters and disposes cleanly.
    - Run both the new test fixture and the full solution test suite to confirm zero regressions.
  </action>
  <verify>
    <automated>dotnet test tests/Valt.Tests/Valt.Tests.csproj --filter "FullyQualifiedName~BitcoinQuoteProviderTests" && dotnet test Valt.sln</automated>
  </verify>
  <done>All new BitcoinQuoteProviderTests and the entire Valt.sln test suite pass with 0 failures.</done>
</task>

</tasks>

<verification>
- `dotnet build Valt.sln` succeeds with 0 errors.
- `dotnet test Valt.sln` passes with 0 failures, including `BitcoinQuoteProviderTests` and `MainViewModelModalCommandTests`.
- All 19 `BitcoinQuote_01`..`BitcoinQuote_19` keys exist in `language.resx`, `language.pt-BR.resx`, `language.es.resx`, and `language.Designer.cs`.
- `MainView.axaml` footer uses `ColumnDefinitions="Auto, *, Auto"` with `TextTrimming="CharacterEllipsis"` and `ToolTip.Tip="{Binding CurrentQuote}"`.
</verification>

<success_criteria>
- Bottom status bar displays randomized famous Bitcoin quotes in `"Phrase" - Author` format in the middle section.
- Quotes rotate every 5 minutes without immediate repeats.
- All 19 quotes are localized in English, Brazilian Portuguese, and Spanish, and live language switching updates the active quote immediately.
- Long quotes truncate cleanly with ellipsis and display the full quote + author on hover via ToolTip without affecting left/right status bar controls.
- Full solution builds and all unit tests pass.
</success_criteria>

<output>
After completion, create `.planning/quick/261209-nak-add-bitcoin-quotes-to-status-bar/261209-nak-SUMMARY.md`
</output>

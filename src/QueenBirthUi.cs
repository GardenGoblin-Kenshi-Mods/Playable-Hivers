using System.Numerics;
using Meitou.Game.Ui;
using Meitou.Modding;
using Meitou.Simulation;
using Meitou.Simulation.Bodies;

namespace PlayableHivers;

/// <summary>Snapshot of one selectable offspring caste card inside the Queen birth picker modal.</summary>
public readonly record struct BirthCardOption(
    BirthKind Kind,
    string CasteName,
    string PreviewRecordId,
    float HungerCost,
    int HungerCostDisplay,
    bool IsAffordable,
    int HungerAfterBirthDisplay,
    int HungerDeficitDisplay,
    bool IsSelected);

/// <summary>
/// Registers the single hold-right-click <c>Give birth</c> verb for player Queens and renders the
/// native single-select birth card-list modal on <see cref="UiSlots.Overlay"/> (<see cref="UiOverlayLayer.Popup"/>).
/// </summary>
public sealed class QueenBirthUi : IUiExtension
{
    const float MaxHungerScale = MedicalState.MaxHunger; // 3.0f == 300 displayed hunger
    const int MaxHungerDisplay = 300;
    const string BackdropStyleName = "birth-backdrop";
    const string WindowStyleName = "birth-window";
    const string SectionStyleName = "birth-section";
    const string CardStyleName = "birth-card";
    const string CardSelectedStyleName = "birth-card-selected";
    const string PortraitFrameStyleName = "birth-portrait-frame";
    const string BarEmptyStyleName = "birth-bar-empty";
    const string BarFillStyleName = "birth-bar-fill";
    const string BarFrameStyleName = "birth-bar-frame";
    const string ButtonStyleName = "birth-button";
    const string TitleStyleName = "birth-title";
    const string LabelStyleName = "birth-label";
    const string LabelRightStyleName = "birth-label-right";
    const string SelectCardActionName = "birth-select-card";
    const string ConfirmActionName = "birth-confirm";
    const string CancelActionName = "birth-cancel";

    static readonly Vector4 TextPrimary = new(0.95f, 0.93f, 0.87f, 1f);
    static readonly Vector4 TextGold = new(0.98f, 0.84f, 0.42f, 1f);
    static readonly Vector4 TextMuted = new(0.70f, 0.68f, 0.63f, 1f);
    static readonly Vector4 TextGood = new(0.68f, 0.90f, 0.62f, 1f);
    static readonly Vector4 TextBad = new(0.96f, 0.42f, 0.38f, 1f);
    static readonly Vector4 BarGoodTint = new(0.84f, 0.72f, 0.34f, 1f);
    static readonly Vector4 BarLowTint = new(0.88f, 0.34f, 0.28f, 1f);

    readonly SettingsBridge _settings;
    readonly PlayableHiversTranslator _translator;
    readonly OffspringHub? _offspring;
    readonly Func<IDisposable?>? _holdPause;
    readonly BirthCooldownTracker? _cooldowns;
    readonly Action<string> _log;

    // Host-thread UI state.
    CharacterId _openQueenId = CharacterId.None;
    CharacterSnapshot? _fallbackQueenSnapshot;
    WorldSnapshot? _latestSnapshot;
    float _uiScale = 1f;
    BirthKind? _selectedKind;
    Func<long>? _tickProvider;
    Action<SimCommand>? _enqueue;
    IDisposable? _pauseHold;
    volatile bool _closeRequested;
    int _lastWorldNumber = -1;
    int _lastSeatId = -1;

    // Registered namespaced style/action keys populated in Register(...).
    string _backdropStyle = "";
    string _windowStyle = "";
    string _sectionStyle = "";
    string _cardStyle = "";
    string _cardSelectedStyle = "";
    string _portraitFrameStyle = "";
    string _barEmptyStyle = "";
    string _barFillStyle = "";
    string _barFrameStyle = "";
    string _buttonStyle = "";
    string _titleStyle = "";
    string _labelStyle = "";
    string _labelRightStyle = "";
    string _selectCardAction = "";
    string _confirmAction = "";
    string _cancelAction = "";

    public QueenBirthUi(Action<string> log)
        : this(new SettingsBridge(new HiveSettings()), PlayableHiversTranslator.English, offspring: null, modInterface: null, cooldowns: null, log: log)
    {
    }

    public QueenBirthUi(SettingsBridge settings)
        : this(settings, PlayableHiversTranslator.English, offspring: null, modInterface: null, cooldowns: null, log: null)
    {
    }

    public QueenBirthUi(
        SettingsBridge settings,
        PlayableHiversTranslator? translator = null,
        OffspringHub? offspring = null,
        ModInterface? modInterface = null,
        BirthCooldownTracker? cooldowns = null,
        Action<string>? log = null)
        : this(
            settings,
            translator,
            offspring,
            holdPause: modInterface is null ? null : () => modInterface.HoldPause(),
            cooldowns,
            log)
    {
    }

    QueenBirthUi(
        SettingsBridge settings,
        PlayableHiversTranslator? translator,
        OffspringHub? offspring,
        Func<IDisposable?>? holdPause,
        BirthCooldownTracker? cooldowns,
        Action<string>? log)
    {
        _settings = settings;
        _translator = translator ?? PlayableHiversTranslator.English;
        _offspring = offspring;
        _holdPause = holdPause;
        _cooldowns = cooldowns;
        _log = log ?? (static _ => { });
    }

    internal static QueenBirthUi CreateForTests(
        SettingsBridge settings,
        Func<IDisposable?>? holdPause,
        PlayableHiversTranslator? translator = null,
        OffspringHub? offspring = null) =>
        new(settings, translator, offspring, holdPause, cooldowns: null, log: null);

    /// <summary>Implements <see cref="IUiExtension.Id"/>.</summary>
    public string Id => "playable-hivers";

    /// <summary>Whether the single-select Queen birth card-list modal is currently open.</summary>
    public bool IsOpen => !_closeRequested && !_openQueenId.IsNone;

    /// <summary>The Queen currently targeted by the birth modal, or <see cref="CharacterId.None"/> when closed.</summary>
    public CharacterId OpenQueenId => _closeRequested ? CharacterId.None : _openQueenId;

    /// <summary>The single currently selected offspring caste in the open modal, or <c>null</c> if none is selected.</summary>
    public BirthKind? SelectedKind => _closeRequested ? null : _selectedKind;

    /// <summary>Implements <see cref="IUiExtension.Register"/>.</summary>
    public void Register(UiRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);

        _backdropStyle = registration.RegisterStyle(BackdropStyleName, new UiStyle
        {
            Background = new Vector4(0f, 0f, 0f, 0.55f),
        });
        _windowStyle = registration.RegisterStyle(WindowStyleName, new UiStyle
        {
            Skin = "Kenshi_FloatingPanelSkin",
            Background = new Vector4(0.08f, 0.07f, 0.06f, 0.95f),
        });
        _sectionStyle = registration.RegisterStyle(SectionStyleName, new UiStyle
        {
            Skin = "Kenshi_GenericTextBoxSkin",
            Background = new Vector4(0.11f, 0.10f, 0.08f, 0.92f),
        });
        _cardStyle = registration.RegisterStyle(CardStyleName, new UiStyle
        {
            Skin = "Kenshi_GenericTextBoxSkin",
            Background = new Vector4(0.11f, 0.10f, 0.09f, 0.90f),
            Hover = new Vector4(0.18f, 0.16f, 0.12f, 0.94f),
            Active = new Vector4(0.22f, 0.19f, 0.13f, 0.96f),
        });
        _cardSelectedStyle = registration.RegisterStyle(CardSelectedStyleName, new UiStyle
        {
            Skin = "Kenshi_GenericTextBoxSkin",
            Background = new Vector4(0.24f, 0.20f, 0.11f, 0.96f),
            Hover = new Vector4(0.28f, 0.23f, 0.13f, 0.98f),
            Active = new Vector4(0.31f, 0.25f, 0.14f, 1f),
        });
        _portraitFrameStyle = registration.RegisterStyle(PortraitFrameStyleName, new UiStyle
        {
            Skin = "Kenshi_PortraitFrameSkin",
        });
        _barEmptyStyle = registration.RegisterStyle(BarEmptyStyleName, new UiStyle
        {
            Skin = "Kenshi_ProgressBarEmptySkin",
        });
        _barFillStyle = registration.RegisterStyle(BarFillStyleName, new UiStyle
        {
            Skin = "Kenshi_ProgressBarFilledSkin",
        });
        _barFrameStyle = registration.RegisterStyle(BarFrameStyleName, new UiStyle
        {
            Skin = "Kenshi_ProgressBarSkin",
        });
        _buttonStyle = registration.RegisterStyle(ButtonStyleName, new UiStyle
        {
            Skin = "Kenshi_Button1Skin",
            Background = new Vector4(0.16f, 0.14f, 0.10f, 0.92f),
            Hover = new Vector4(0.24f, 0.20f, 0.14f, 0.96f),
            Active = new Vector4(0.29f, 0.24f, 0.16f, 1f),
            Disabled = new Vector4(0.09f, 0.08f, 0.07f, 0.65f),
            Text = TextPrimary,
            TextAlign = "Center",
        });
        _titleStyle = registration.RegisterStyle(TitleStyleName, new UiStyle
        {
            Text = TextGold,
            FontName = "Kenshi_StandardFont_Medium",
            TextScale = 1.15f,
            TextAlign = "Left VCenter",
        });
        _labelStyle = registration.RegisterStyle(LabelStyleName, new UiStyle
        {
            Text = TextPrimary,
            FontName = "Kenshi_StandardFont_Medium",
            TextAlign = "Left VCenter",
        });
        _labelRightStyle = registration.RegisterStyle(LabelRightStyleName, new UiStyle
        {
            Text = TextPrimary,
            FontName = "Kenshi_StandardFont_Medium",
            TextAlign = "Right VCenter",
        });

        _selectCardAction = registration.RegisterAction(SelectCardActionName, HandleSelectCard);
        _confirmAction = registration.RegisterAction(ConfirmActionName, _ => Confirm());
        _cancelAction = registration.RegisterAction(CancelActionName, _ => Close());

        registration.AddCharacterMenuVerbs(Verbs);
        registration.AddKeyInput(HandleKeyInput);
        registration.Contribute(UiSlots.Overlay, BuildModal, order: 50);
    }

    /// <summary>Queues a newborn for the post-birth character editor gate.</summary>
    public static void OpenCharacterEditor(CharacterId character, float knockOutSeconds) =>
        BirthEditorGate.Queue(character, knockOutSeconds);

    /// <summary>Requests closing the birth modal cleanly on the next host frame (safe to call from <see cref="IWorldReady.Ready"/>).</summary>
    public void RequestCloseFromWorldReady() => _closeRequested = true;

    /// <summary>Refreshes live snapshot and UI scale on the host thread from <c>ModContext.AddFrame</c>.</summary>
    public void UpdateFrame(ModFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        UpdateSnapshot(frame.Snapshot, frame.UiScale, frame.WorldNumber);
    }

    /// <summary>Refreshes cached snapshot state on the host thread and auto-closes on world/seat change or ineligibility.</summary>
    internal void UpdateSnapshot(WorldSnapshot? snapshot, float uiScale, int worldNumber = -1)
    {
        if (float.IsFinite(uiScale) && uiScale > 0f)
            _uiScale = uiScale;

        bool worldChanged = _lastWorldNumber != -1 && worldNumber != -1 && worldNumber != _lastWorldNumber;
        bool seatChanged = snapshot is not null && _lastSeatId != -1 && snapshot.Viewer.SeatId != _lastSeatId;
        if (worldNumber != -1)
            _lastWorldNumber = worldNumber;
        if (snapshot is not null)
            _lastSeatId = snapshot.Viewer.SeatId;

        _latestSnapshot = snapshot;
        if (snapshot is null || _closeRequested || worldChanged || seatChanged)
        {
            Close();
            return;
        }

        if (_openQueenId.IsNone)
            return;

        if (_pauseHold is not null && !ShouldHoldPause())
        {
            _pauseHold.Dispose();
            _pauseHold = null;
        }

        if (!LiveAllowQueenBirths() || ResolveOpenQueenSnapshot() is null)
        {
            _log("birth modal auto-closed: Queen unavailable or Queen births disabled");
            Close();
        }
    }

    /// <summary>Closes the birth modal and releases any pause hold (host thread).</summary>
    public void Close()
    {
        bool wasOpen = !_openQueenId.IsNone;
        _closeRequested = false;
        _openQueenId = CharacterId.None;
        _fallbackQueenSnapshot = null;
        _selectedKind = null;
        _tickProvider = null;
        _enqueue = null;
        _pauseHold?.Dispose();
        _pauseHold = null;

        if (wasOpen)
            _log("birth modal closed");
    }

    /// <summary>Selects a single offspring caste inside the open birth modal, replacing any prior selection.</summary>
    public bool Select(BirthKind kind)
    {
        DrainPendingClose();
        if (!LiveAllowQueenBirths()
            || ResolveOpenQueenSnapshot() is not { } queenSnapshot
            || QueenProfile.Of(queenSnapshot.Appearance?.Race?.StringId ?? "") is not { } queen)
        {
            return false;
        }

        var availableKinds = queen.AvailableKinds(_settings, ServerRules);
        if (!availableKinds.Contains(kind))
            return false;

        _selectedKind = kind;
        _log(FormattableString.Invariant($"birth modal selected caste: {kind} for queen {_openQueenId}"));
        return true;
    }

    /// <summary>Enqueues <see cref="QueenBirthCommand"/> for the single selected caste and closes the modal if eligible.</summary>
    public bool Confirm()
    {
        DrainPendingClose();
        if (_selectedKind is not { } selectedKind
            || _enqueue is null
            || _tickProvider is null
            || !LiveAllowQueenBirths()
            || ResolveOpenQueenSnapshot() is not { } queenSnapshot
            || QueenProfile.Of(queenSnapshot.Appearance?.Race?.StringId ?? "") is not { } queen)
        {
            return false;
        }

        var options = BuildOptions(queenSnapshot, queen);
        BirthCardOption? chosen = null;
        foreach (var option in options)
        {
            if (option.Kind == selectedKind)
            {
                chosen = option;
                break;
            }
        }

        bool isUnconscious = IsQueenUnconscious(queenSnapshot);
        bool isOnCooldown = IsQueenOnCooldown(queenSnapshot.Id, out _);
        if (isUnconscious || chosen is not { IsAffordable: true } || isOnCooldown)
            return false;

        long tick = _tickProvider();
        var queenId = queenSnapshot.Id;
        var enqueue = _enqueue;
        _log(FormattableString.Invariant($"birth modal confirmed: queen {queenId}, kind {selectedKind}, tick {tick}"));
        Close();
        enqueue(new QueenBirthCommand(queenId, selectedKind) { Tick = tick });
        return true;
    }

    /// <summary>Returns the single <c>Give birth</c> context-menu verb for an eligible conscious selected player Queen.</summary>
    internal IEnumerable<UiMenuVerb> Verbs(UiMenuContext context)
    {
        if (!LiveAllowQueenBirths()
            || !PlayerFactionHelper.IsViewerControlled(_latestSnapshot, context.Target)
            || context.Target.Body?.Dead == true
            || IsQueenUnconscious(context.Target)
            || !context.Selected.Contains(context.Target.Id)
            || QueenProfile.Of(context.Target.Appearance?.Race?.StringId ?? "") is null)
        {
            return [];
        }

        return [new UiMenuVerb(_translator.Tr("Give birth"), () => OpenModal(context))];
    }

    /// <summary>Builds the ordered single-select card options for <paramref name="queenSnapshot"/> under live settings.</summary>
    internal IReadOnlyList<BirthCardOption> BuildOptions(CharacterSnapshot queenSnapshot, QueenProfile queen)
    {
        float currentHunger = queenSnapshot.Body?.Hunger ?? 0f;
        int currentHungerDisplay = RoundHungerDisplay(currentHunger);
        var serverRules = ServerRules;
        var availableKinds = queen.AvailableKinds(_settings, serverRules);
        var options = new List<BirthCardOption>(availableKinds.Count);

        foreach (var kind in availableKinds)
        {
            float hungerCost = queen.HungerCost(kind, _settings, serverRules);
            int hungerCostDisplay = RoundHungerDisplay(hungerCost);
            bool isAffordable = currentHunger >= hungerCost;
            int afterBirthDisplay = Math.Max(0, currentHungerDisplay - hungerCostDisplay);
            int deficitDisplay = Math.Max(1, hungerCostDisplay - currentHungerDisplay);

            string defaultRecordId = queen.SpawnRecordId(kind);
            string previewRecordId = _offspring?.ResolveSpawn(queen.RaceId, kind).CharacterId ?? defaultRecordId;
            options.Add(new BirthCardOption(
                Kind: kind,
                CasteName: QueenProfile.CasteName(kind, _translator),
                PreviewRecordId: previewRecordId,
                HungerCost: hungerCost,
                HungerCostDisplay: hungerCostDisplay,
                IsAffordable: isAffordable,
                HungerAfterBirthDisplay: afterBirthDisplay,
                HungerDeficitDisplay: deficitDisplay,
                IsSelected: _selectedKind == kind));
        }

        return options;
    }

    void OpenModal(UiMenuContext context)
    {
        DrainPendingClose();
        if (!LiveAllowQueenBirths()
            || !PlayerFactionHelper.IsViewerControlled(_latestSnapshot, context.Target)
            || context.Target.Body?.Dead == true
            || IsQueenUnconscious(context.Target)
            || QueenProfile.Of(context.Target.Appearance?.Race?.StringId ?? "") is null)
        {
            return;
        }

        if (!_openQueenId.IsNone)
            Close();

        _openQueenId = context.Target.Id;
        _fallbackQueenSnapshot = context.Target;
        _selectedKind = null;
        _tickProvider = () => context.Tick;
        _enqueue = context.Enqueue;
        _pauseHold ??= ShouldHoldPause() ? _holdPause?.Invoke() : null;
        _log(FormattableString.Invariant($"birth modal opened: queen {_openQueenId}"));
    }

    void DrainPendingClose()
    {
        if (_closeRequested)
            Close();
    }

    void HandleSelectCard(UiActionContext actionContext)
    {
        if (Enum.TryParse<BirthKind>(actionContext.Argument, ignoreCase: false, out var kind) && Enum.IsDefined(kind))
            Select(kind);
    }

    bool HandleKeyInput(UiKeyInput input)
    {
        DrainPendingClose();
        if (!IsOpen)
            return false;

        if (input.Cancel)
        {
            Close();
            return true;
        }

        return false;
    }

    CharacterSnapshot? ResolveOpenQueenSnapshot()
    {
        if (_openQueenId.IsNone)
            return null;

        CharacterSnapshot? candidate = null;
        if (_latestSnapshot is not null)
        {
            foreach (var character in _latestSnapshot.Characters)
            {
                if (character.Id == _openQueenId)
                {
                    candidate = character;
                    break;
                }
            }
        }
        else
        {
            candidate = _fallbackQueenSnapshot;
        }

        bool isValidLivingQueen = candidate is not null
            && PlayerFactionHelper.IsViewerControlled(_latestSnapshot, candidate)
            && candidate.Body?.Dead != true
            && QueenProfile.Of(candidate.Appearance?.Race?.StringId ?? "") is not null;
        return isValidLivingQueen ? candidate : null;
    }

    PlayableHiversServerRulesSnapshot? ServerRules => _latestSnapshot?.Extra<PlayableHiversServerRulesSnapshot>();

    bool LiveAllowQueenBirths() => ServerRules?.AllowQueenBirths ?? _settings.LiveAllowQueenBirths();

    int LiveBirthCooldownHours() => ServerRules?.BirthCooldownHours ?? _settings.LiveBirthCooldownHours();

    internal bool ShouldHoldPause() =>
        _latestSnapshot is not { Viewer.SeatId: > 0 } && (_latestSnapshot?.Players.Count ?? 0) <= 1;

    bool IsQueenOnCooldown(CharacterId queenId, out double remainingHours)
    {
        remainingHours = 0d;
        int cooldownHours = LiveBirthCooldownHours();
        if (cooldownHours <= 0)
            return false;

        if (_latestSnapshot?.Extra<BirthCooldownSnapshot>() is { } snapshotCooldowns)
            return snapshotCooldowns.TryGetRemainingHours(queenId, cooldownHours, out remainingHours);

        return _cooldowns is not null && _cooldowns.TryGetRemainingHours(queenId, cooldownHours, out remainingHours);
    }

    UiNode BuildModal(UiFrameContext frame)
    {
        DrainPendingClose();
        if (!IsOpen
            || !LiveAllowQueenBirths()
            || ResolveOpenQueenSnapshot() is not { } queenSnapshot
            || QueenProfile.Of(queenSnapshot.Appearance?.Race?.StringId ?? "") is not { } queen)
        {
            if (!_openQueenId.IsNone)
                Close();

            return new UiNode("birth-modal", UiNodeKind.Panel) { Visible = false };
        }

        float scale = _uiScale > 0f && float.IsFinite(_uiScale)
            ? _uiScale
            : Math.Clamp(frame.Viewport.Height / 1080f, 0.75f, 2f);

        var options = BuildOptions(queenSnapshot, queen);

        // If a live setting hid the currently selected caste (e.g. toggling Queen/Praetorian off), clear selection.
        BirthCardOption? selectedOption = null;
        if (_selectedKind is { } activeKind)
        {
            foreach (var option in options)
            {
                if (option.Kind == activeKind)
                {
                    selectedOption = option;
                    break;
                }
            }

            if (selectedOption is null)
                _selectedKind = null;
        }

        bool isUnconscious = IsQueenUnconscious(queenSnapshot);
        bool isOnCooldown = IsQueenOnCooldown(queenSnapshot.Id, out double remainingCooldownHours);
        bool canConfirm = !isUnconscious && selectedOption is { IsAffordable: true } && !isOnCooldown;

        float currentHunger = queenSnapshot.Body?.Hunger ?? 0f;
        int currentHungerDisplay = RoundHungerDisplay(currentHunger);
        string currentHungerText = FormattableString.Invariant($"{currentHungerDisplay}");
        float hungerFraction = Math.Clamp(currentHunger / MaxHungerScale, 0f, 1f);

        float padding = 14f * scale;
        float sectionGap = 10f * scale;
        float headerHeight = 98f * scale;
        float footerHeight = 76f * scale;
        float cardHeight = 84f * scale;
        float cardGap = 8f * scale;

        float desiredListHeight = options.Count * cardHeight + Math.Max(0, options.Count - 1) * cardGap + 8f * scale;
        float maxWindowHeight = Math.Max(280f, frame.Viewport.Height - 40f);
        float maxListHeight = Math.Max(110f, maxWindowHeight - padding * 2f - headerHeight - footerHeight - sectionGap * 2f);
        float listHeight = Math.Min(desiredListHeight, maxListHeight);

        float windowWidth = Math.Min(Math.Max(340f, frame.Viewport.Width - 40f), 560f * scale);
        float windowHeight = Math.Min(maxWindowHeight, padding * 2f + headerHeight + listHeight + footerHeight + sectionGap * 2f);
        float windowLeft = MathF.Round((frame.Viewport.Width - windowWidth) * 0.5f);
        float windowTop = MathF.Round((frame.Viewport.Height - windowHeight) * 0.5f);

        var backdrop = new UiNode("birth-modal", UiNodeKind.Panel)
        {
            Layer = UiOverlayLayer.Popup,
            Placement = UiPlacement.Fill,
            Style = _backdropStyle,
            Pickable = true,
        };

        var window = new UiNode("birth-window", UiNodeKind.Panel)
        {
            Placement = new UiPlacement(windowWidth, windowHeight, Left: windowLeft, Top: windowTop),
            Style = _windowStyle,
            Flow = UiFlow.Column,
            Padding = padding,
            Gap = sectionGap,
            Pickable = true,
        };

        window.Children.Add(BuildHeader(queenSnapshot, currentHungerText, hungerFraction, isUnconscious, isOnCooldown, remainingCooldownHours, headerHeight, scale));
        window.Children.Add(BuildCardList(options, listHeight, cardHeight, cardGap, scale));
        window.Children.Add(BuildFooter(selectedOption, currentHungerText, isUnconscious, isOnCooldown, remainingCooldownHours, canConfirm, footerHeight, scale));

        backdrop.Children.Add(window);
        return backdrop;
    }

    UiNode BuildHeader(
        CharacterSnapshot queenSnapshot,
        string currentHungerText,
        float hungerFraction,
        bool isUnconscious,
        bool isOnCooldown,
        double remainingCooldownHours,
        float headerHeight,
        float scale)
    {
        float inset = 10f * scale;
        float portraitSize = headerHeight - inset * 2f;
        float closeSize = 26f * scale;
        float infoLeft = portraitSize + 12f * scale;
        float infoRight = closeSize + 10f * scale;

        var header = new UiNode("birth-header", UiNodeKind.Panel)
        {
            Placement = new UiPlacement(UiLength.Fill, headerHeight),
            Style = _sectionStyle,
            Padding = inset,
            Pickable = false,
        };

        header.Children.Add(new UiNode("birth-queen-portrait", UiNodeKind.Image)
        {
            Placement = new UiPlacement(portraitSize, portraitSize, Left: 0f, Top: 0f),
            PortraitOf = queenSnapshot.Id,
            Pickable = false,
        });
        header.Children.Add(new UiNode("birth-queen-portrait-frame", UiNodeKind.Panel)
        {
            Placement = new UiPlacement(portraitSize, portraitSize, Left: 0f, Top: 0f),
            Style = _portraitFrameStyle,
            Pickable = false,
        });

        var infoColumn = new UiNode("birth-header-info", UiNodeKind.Panel)
        {
            Placement = new UiPlacement(new UiLength(-(infoLeft + infoRight), 1f), UiLength.Fill, Left: infoLeft, Top: 0f),
            Flow = UiFlow.Column,
            Gap = 4f * scale,
            Pickable = false,
        };

        string titleText = string.IsNullOrWhiteSpace(queenSnapshot.Name)
            ? _translator.Tr("Give birth")
            : _translator.TrFormat("Give birth — {1}", queenSnapshot.Name);
        infoColumn.Children.Add(new UiNode("birth-title", UiNodeKind.Label)
        {
            Placement = new UiPlacement(UiLength.Fill, 22f * scale),
            Style = _titleStyle,
            Text = titleText,
            Pickable = false,
        });

        string hungerLine = _translator.TrFormat("Queen hunger: {1} / {2}", currentHungerText, FormattableString.Invariant($"{MaxHungerDisplay}"));
        infoColumn.Children.Add(new UiNode("birth-queen-hunger", UiNodeKind.Label)
        {
            Placement = new UiPlacement(UiLength.Fill, 18f * scale),
            Style = _labelStyle,
            Text = hungerLine,
            TextColour = hungerFraction < 0.35f ? TextBad : TextPrimary,
            Pickable = false,
        });

        var hungerBar = new UiNode("birth-queen-hunger-bar", UiNodeKind.Panel)
        {
            Placement = new UiPlacement(UiLength.Fill, 12f * scale),
            Pickable = false,
        };
        hungerBar.Children.Add(new UiNode("birth-queen-hunger-bar-empty", UiNodeKind.Panel)
        {
            Placement = UiPlacement.Fill,
            Style = _barEmptyStyle,
            Pickable = false,
        });
        if (hungerFraction > 0f)
        {
            hungerBar.Children.Add(new UiNode("birth-queen-hunger-bar-fill", UiNodeKind.Panel)
            {
                Placement = new UiPlacement(new UiLength(0f, hungerFraction), UiLength.Fill),
                Style = _barFillStyle,
                Tint = hungerFraction < 0.35f ? BarLowTint : BarGoodTint,
                Pickable = false,
            });
        }

        hungerBar.Children.Add(new UiNode("birth-queen-hunger-bar-frame", UiNodeKind.Panel)
        {
            Placement = UiPlacement.Fill,
            Style = _barFrameStyle,
            Pickable = false,
        });
        infoColumn.Children.Add(hungerBar);

        string subLine = isUnconscious
            ? _translator.Tr("The Queen cannot give birth while unconscious.")
            : isOnCooldown
                ? _translator.TrFormat("Cooldown: {1,num=fix,p=1} h remaining", remainingCooldownHours)
                : _translator.Tr("Select one caste to give birth.");
        infoColumn.Children.Add(new UiNode("birth-header-status", UiNodeKind.Label)
        {
            Placement = new UiPlacement(UiLength.Fill, 18f * scale),
            Style = _labelStyle,
            Text = subLine,
            TextColour = isUnconscious || isOnCooldown ? TextBad : TextMuted,
            TextScale = 0.92f,
            Pickable = false,
        });

        header.Children.Add(infoColumn);
        header.Children.Add(new UiNode("birth-close", UiNodeKind.Button)
        {
            Placement = new UiPlacement(closeSize, closeSize, Top: 0f, Right: 0f),
            Style = _buttonStyle,
            Text = "X",
            Action = _cancelAction,
            Tooltip = _translator.Tr("Cancel"),
        });

        return header;
    }

    UiNode BuildCardList(IReadOnlyList<BirthCardOption> options, float listHeight, float cardHeight, float cardGap, float scale)
    {
        var list = new UiNode("birth-card-list", UiNodeKind.ScrollView)
        {
            Placement = new UiPlacement(UiLength.Fill, listHeight),
            Flow = UiFlow.Column,
            Padding = 4f * scale,
            Gap = cardGap,
            ScrollStep = 32f * scale,
            Pickable = true,
        };

        foreach (var option in options)
            list.Children.Add(BuildCard(option, cardHeight, scale));

        return list;
    }

    UiNode BuildCard(BirthCardOption option, float cardHeight, float scale)
    {
        float cardInset = 8f * scale;
        float portraitSize = cardHeight - cardInset * 2f;
        float badgeWidth = 104f * scale;
        float textLeft = portraitSize + 12f * scale;
        float textRight = badgeWidth + 8f * scale;
        string kindName = option.Kind.ToString();

        string costText = FormattableString.Invariant($"{option.HungerCostDisplay}");
        string costLine = _translator.TrFormat("Hunger cost: {1}", costText);
        string afterLine = option.IsAffordable
            ? _translator.TrFormat("After birth: {1}", FormattableString.Invariant($"{option.HungerAfterBirthDisplay}"))
            : _translator.TrFormat("Need {1} more hunger", FormattableString.Invariant($"{option.HungerDeficitDisplay}"));

        var card = new UiNode($"birth-card-{kindName}", UiNodeKind.Button)
        {
            Placement = new UiPlacement(UiLength.Fill, cardHeight),
            Style = option.IsSelected ? _cardSelectedStyle : _cardStyle,
            Action = _selectCardAction,
            Argument = kindName,
            Padding = cardInset,
            Pickable = true,
        };

        card.Children.Add(new UiNode($"birth-card-portrait-{kindName}", UiNodeKind.Image)
        {
            Placement = new UiPlacement(portraitSize, portraitSize, Left: 0f, Top: 0f),
            Portrait = option.PreviewRecordId,
            Pickable = false,
        });
        card.Children.Add(new UiNode($"birth-card-portrait-frame-{kindName}", UiNodeKind.Panel)
        {
            Placement = new UiPlacement(portraitSize, portraitSize, Left: 0f, Top: 0f),
            Style = _portraitFrameStyle,
            Pickable = false,
        });

        var details = new UiNode($"birth-card-details-{kindName}", UiNodeKind.Panel)
        {
            Placement = new UiPlacement(new UiLength(-(textLeft + textRight), 1f), UiLength.Fill, Left: textLeft, Top: 0f),
            Flow = UiFlow.Column,
            Gap = 3f * scale,
            Pickable = false,
        };
        details.Children.Add(new UiNode($"birth-card-name-{kindName}", UiNodeKind.Label)
        {
            Placement = new UiPlacement(UiLength.Fill, 22f * scale),
            Style = _labelStyle,
            Text = option.CasteName,
            TextScale = 1.08f,
            TextColour = option.IsSelected ? TextGold : TextPrimary,
            Pickable = false,
        });
        details.Children.Add(new UiNode($"birth-card-cost-{kindName}", UiNodeKind.Label)
        {
            Placement = new UiPlacement(UiLength.Fill, 18f * scale),
            Style = _labelStyle,
            Text = costLine,
            TextColour = option.IsAffordable ? TextPrimary : TextBad,
            Pickable = false,
        });
        details.Children.Add(new UiNode($"birth-card-after-{kindName}", UiNodeKind.Label)
        {
            Placement = new UiPlacement(UiLength.Fill, 18f * scale),
            Style = _labelStyle,
            Text = afterLine,
            TextScale = 0.92f,
            TextColour = option.IsAffordable ? TextGood : TextBad,
            Pickable = false,
        });
        card.Children.Add(details);

        card.Children.Add(new UiNode($"birth-card-badge-{kindName}", UiNodeKind.Label)
        {
            Placement = new UiPlacement(badgeWidth, 24f * scale, Top: (portraitSize - 24f * scale) * 0.5f, Right: 2f * scale),
            Style = _labelRightStyle,
            Text = option.IsSelected ? _translator.Tr("[X] Selected") : "[ ]",
            TextColour = option.IsSelected ? TextGold : TextMuted,
            Pickable = false,
        });

        return card;
    }

    UiNode BuildFooter(
        BirthCardOption? selectedOption,
        string currentHungerText,
        bool isUnconscious,
        bool isOnCooldown,
        double remainingCooldownHours,
        bool canConfirm,
        float footerHeight,
        float scale)
    {
        float inset = 10f * scale;
        float buttonHeight = 30f * scale;
        float cancelWidth = 108f * scale;
        float confirmWidth = 148f * scale;
        float buttonGap = 8f * scale;

        string summaryText;
        Vector4 summaryColour;
        if (isUnconscious)
        {
            summaryText = _translator.Tr("The Queen cannot give birth while unconscious.");
            summaryColour = TextBad;
        }
        else if (isOnCooldown)
        {
            summaryText = _translator.TrFormat(
                "The Queen must wait {1,num=fix,p=1} more hour(s) before giving birth again.",
                remainingCooldownHours);
            summaryColour = TextBad;
        }
        else if (selectedOption is null)
        {
            summaryText = _translator.Tr("Select one caste to give birth.");
            summaryColour = TextMuted;
        }
        else if (!selectedOption.Value.IsAffordable)
        {
            string requiredText = FormattableString.Invariant($"{selectedOption.Value.HungerCostDisplay}");
            summaryText = _translator.TrFormat("The Queen needs {1} hunger to give birth.", requiredText);
            summaryColour = TextBad;
        }
        else
        {
            string costText = FormattableString.Invariant($"{selectedOption.Value.HungerCostDisplay}");
            summaryText = _translator.TrFormat(
                "Selected: {1} — Cost: {2} (Queen: {3})",
                selectedOption.Value.CasteName,
                costText,
                currentHungerText);
            summaryColour = TextGold;
        }

        var footer = new UiNode("birth-footer", UiNodeKind.Panel)
        {
            Placement = new UiPlacement(UiLength.Fill, footerHeight),
            Style = _sectionStyle,
            Padding = inset,
            Pickable = false,
        };

        footer.Children.Add(new UiNode("birth-summary", UiNodeKind.Label)
        {
            Placement = new UiPlacement(UiLength.Fill, 20f * scale, Left: 0f, Top: 0f),
            Style = _labelStyle,
            Text = summaryText,
            TextColour = summaryColour,
            TextScale = 0.95f,
            Pickable = false,
        });

        footer.Children.Add(new UiNode("birth-cancel", UiNodeKind.Button)
        {
            Placement = new UiPlacement(cancelWidth, buttonHeight, Right: confirmWidth + buttonGap, Bottom: 0f),
            Style = _buttonStyle,
            Text = _translator.Tr("Cancel"),
            Action = _cancelAction,
        });

        footer.Children.Add(new UiNode("birth-confirm", UiNodeKind.Button)
        {
            Placement = new UiPlacement(confirmWidth, buttonHeight, Right: 0f, Bottom: 0f),
            Style = _buttonStyle,
            Text = _translator.Tr("Give birth"),
            Action = _confirmAction,
            Enabled = canConfirm,
        });

        return footer;
    }

    static bool IsQueenUnconscious(CharacterSnapshot queenSnapshot) =>
        queenSnapshot.Body?.Unconscious == true;

    static int RoundHungerDisplay(float hunger) =>
        float.IsFinite(hunger) ? (int)MathF.Round(Math.Max(0f, hunger) * 100f) : 0;
}

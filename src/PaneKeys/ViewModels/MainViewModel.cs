using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Threading;
using PaneKeys.Configuration;
using PaneKeys.Input;
using PaneKeys.Models;
using PaneKeys.Native;

namespace PaneKeys.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly ConfigStore _store;
    private readonly HotkeyService _hotkeys;
    private readonly WindowPlacementService _placement;
    private readonly HoldRepeater _holdRepeater = new();
    private readonly DispatcherTimer _saveTimer;
    private readonly ResizeSettingsViewModel _resizeSettings;

    public ColorSettingsViewModel ColorSettings { get; }

    private readonly string? _loadWarning;
    private bool _loading;
    private bool _announcedWarning;
    private bool _loggedFirstBind;
    private string _status = "Loading shortcuts.";
    private readonly Dictionary<string, GroupViewModel> _groups = new(StringComparer.Ordinal);

    // Colors in the order the user put their groups in. Colors not listed follow, in palette order.
    private readonly List<string?> _groupOrder = [];
    private string? _notice;
    private readonly DispatcherTimer _noticeTimer;

    internal MainViewModel(ConfigStore store, HotkeyService hotkeys, WindowPlacementService placement)
    {
        _store = store;
        _hotkeys = hotkeys;
        _placement = placement;
        Items = [];
        Groups = [];
        AddCommand = new RelayCommand(_ => AddItem());
        RemoveCommand = new RelayCommand(parameter =>
        {
            if (parameter is ShortcutItemViewModel item)
            {
                RemoveItem(item);
            }
        });
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            PersistAndBind();
        };

        _noticeTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        _noticeTimer.Tick += (_, _) => ClearNotice();

        _loading = true;
        ConfigLoadResult loaded = _store.Load();
        _loadWarning = loaded.Warning;
        _detailsExpanded = loaded.Config.DetailsExpanded;
        ColorSettings = new ColorSettingsViewModel(loaded.Config.ColorStrength, loaded.Config.DarkMode);
        ColorSettings.Changed += OnColorsChanged;
        _resizeSettings = new ResizeSettingsViewModel(loaded.Config);
        _placement.ResizeStepPercent = _resizeSettings.Percent;
        _resizeSettings.Changed += () =>
        {
            _placement.ResizeStepPercent = _resizeSettings.Percent;
            SchedulePersist();
        };
        AddShortcuts(loaded.Config);
        _loading = false;
        RebuildGroups();
        PersistAndBind();
    }

    private void AddShortcuts(AppConfig config)
    {
        foreach (GroupSettings settings in config.Groups)
        {
            GetGroup(settings.Color, settings);
            _groupOrder.Add(settings.Color);
        }

        foreach (ShortcutItem item in config.Items)
        {
            Items.Add(Track(new ShortcutItemViewModel(item, _resizeSettings, ColorSettings)));
        }
    }

    /// <summary>Writes the shortcuts and groups as they are now to a file of the user's choice.</summary>
    public void Export(string path)
    {
        ShortcutFile.Write(path, BuildConfig(Items.Select(item => item.ToItem()).ToList()));
        Report($"Exported {Count(Items.Count)} to {path}.");
    }

    /// <summary>
    /// Replaces the shortcuts and groups with imported ones. The current ones, if any, are saved next to
    /// <c>config.json</c> first, as a file that can be imported again. Nothing changes if that fails.
    /// </summary>
    public void Import(AppConfig imported)
    {
        string kept = "";
        if (Items.Count > 0)
        {
            string backup = System.IO.Path.Combine(
                System.IO.Path.GetDirectoryName(_store.Path) ?? "",
                $"shortcuts-before-import-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            ShortcutFile.Write(backup, BuildConfig(Items.Select(item => item.ToItem()).ToList()));
            kept = $" The previous ones were saved as {backup}.";
        }

        _holdRepeater.Stop();
        _saveTimer.Stop();
        _loading = true;
        try
        {
            foreach (ShortcutItemViewModel item in Items)
            {
                Untrack(item);
            }

            Items.Clear();
            Groups.Clear();
            _groups.Clear();
            _groupOrder.Clear();
            ColorSettings.Strength = imported.ColorStrength;
            _resizeSettings.Percent = imported.ResizeStepPercent;
            _resizeSettings.RepeatWhileHeld = imported.RepeatWhileHeld;
            _resizeSettings.HoldDelayMs = imported.HoldDelayMs;
            AddShortcuts(imported);
        }
        finally
        {
            _loading = false;
        }

        RebuildGroups();
        Raise(nameof(HasNoItems));
        bool saved = PersistAndBind();
        PaneKeys.AppLog.Write($"Imported {Count(imported.Items.Count)}.{(saved ? "" : " They could not be saved.")}{kept}");
        Report(
            saved
                ? $"Imported {Count(imported.Items.Count)}. {Status}{kept}"
                : $"The imported shortcuts work only until PaneKeys closes. {Status}{kept}",
            stay: !saved);
    }

    public static string Count(int shortcuts) => $"{shortcuts} {(shortcuts == 1 ? "shortcut" : "shortcuts")}";

    /// <summary>All cards in saved order. The window shows them through <see cref="Groups"/>.</summary>
    public ObservableCollection<ShortcutItemViewModel> Items { get; }

    /// <summary>The groups that have cards, in the order the window shows them.</summary>
    public ObservableCollection<GroupViewModel> Groups { get; }

    public ICommand AddCommand { get; }

    public ICommand RemoveCommand { get; }

    private ICommand? _moveUpCommand;
    private ICommand? _moveDownCommand;

    /// <summary>Moves a card one place up inside its color group. Disabled on the group's first card.</summary>
    public ICommand MoveUpCommand => _moveUpCommand ??= new RelayCommand(
        parameter => Move(parameter as ShortcutItemViewModel, -1),
        parameter => CanMove(parameter as ShortcutItemViewModel, -1));

    /// <summary>Moves a card one place down inside its color group. Disabled on the group's last card.</summary>
    public ICommand MoveDownCommand => _moveDownCommand ??= new RelayCommand(
        parameter => Move(parameter as ShortcutItemViewModel, 1),
        parameter => CanMove(parameter as ShortcutItemViewModel, 1));

    private ICommand? _moveGroupUpCommand;
    private ICommand? _moveGroupDownCommand;

    /// <summary>Moves a group one place up. Disabled on the first group.</summary>
    public ICommand MoveGroupUpCommand => _moveGroupUpCommand ??= new RelayCommand(
        parameter => MoveGroup(parameter as GroupViewModel, -1),
        parameter => CanMoveGroup(parameter as GroupViewModel, -1));

    /// <summary>Moves a group one place down. Disabled on the last group.</summary>
    public ICommand MoveGroupDownCommand => _moveGroupDownCommand ??= new RelayCommand(
        parameter => MoveGroup(parameter as GroupViewModel, 1),
        parameter => CanMoveGroup(parameter as GroupViewModel, 1));

    private bool CanMoveGroup(GroupViewModel? group, int step)
    {
        int index = group is null ? -1 : Groups.IndexOf(group);
        int target = index + step;
        return index >= 0 && target >= 0 && target < Groups.Count;
    }

    /// <summary>
    /// Moves a group among the groups on screen. Every shown group's color then gets a fixed place,
    /// and hidden groups keep the places they had, after the shown ones.
    /// </summary>
    private void MoveGroup(GroupViewModel? group, int step)
    {
        if (!CanMoveGroup(group, step))
        {
            return;
        }

        int index = Groups.IndexOf(group!);
        Groups.Move(index, index + step);
        List<string?> shown = Groups.Select(item => item.Color).ToList();
        List<string?> hidden = _groupOrder.Where(color => !shown.Contains(color)).ToList();
        _groupOrder.Clear();
        _groupOrder.AddRange(shown);
        _groupOrder.AddRange(hidden);
        SaveLayout("the group order");
        CommandManager.InvalidateRequerySuggested();
    }

    private int MoveTarget(ShortcutItemViewModel? item, int step)
    {
        int index = item is null ? -1 : Items.IndexOf(item);
        return CardGrouping.Neighbor(Items.Select(card => card.Color).ToList(), index, step);
    }

    private bool CanMove(ShortcutItemViewModel? item, int step) => MoveTarget(item, step) >= 0;

    /// <summary>
    /// Swaps places with the nearest card of the same color. Cards of other colors keep their places,
    /// so the order inside every group is the order in <c>config.json</c>.
    /// </summary>
    private void Move(ShortcutItemViewModel? item, int step)
    {
        int target = MoveTarget(item, step);
        if (target < 0)
        {
            return;
        }

        Items.Move(Items.IndexOf(item!), target);
        RebuildGroups();
        _saveTimer.Stop();
        PersistAndBind();
        CommandManager.InvalidateRequerySuggested();
    }

    public bool HasNoItems => Items.Count == 0;

    private bool _detailsExpanded;

    /// <summary>
    /// Shows or folds the info panel's details.
    /// Saved on its own, without re-registering the shortcuts.
    /// </summary>
    public bool DetailsExpanded
    {
        get => _detailsExpanded;
        set
        {
            if (!Set(ref _detailsExpanded, value))
            {
                return;
            }

            Raise(nameof(DetailsToggleText));
            SaveLayout("the info panel state");
        }
    }

    /// <summary>Saves the window's own state (info panel, group names and folds) without re-registering shortcuts.</summary>
    private void SaveLayout(string what)
    {
        if (_loading)
        {
            return;
        }

        try
        {
            SaveConfig(Items.Select(item => item.ToItem()).ToList());
        }
        catch (Exception ex)
        {
            PaneKeys.AppLog.Write($"Could not save {what}: " + ex.Message);
        }
    }

    private void OnColorsChanged()
    {
        foreach (ShortcutItemViewModel item in Items)
        {
            item.RefreshBrush();
        }

        foreach (GroupViewModel group in _groups.Values)
        {
            group.RefreshBrush();
        }

        SchedulePersist();
    }

    private GroupViewModel GetGroup(string? color, GroupSettings? settings = null)
    {
        string key = color ?? "";
        if (!_groups.TryGetValue(key, out GroupViewModel? group))
        {
            group = new GroupViewModel(color, settings?.Name, settings?.Collapsed ?? false, ColorSettings);
            group.Changed += () => SaveLayout("the groups");
            _groups[key] = group;
        }

        return group;
    }

    /// <summary>Puts every card in the group of its color, and shows only groups that have cards.</summary>
    private void RebuildGroups()
    {
        List<string?> colors = Items.Select(item => item.Color).ToList();
        IReadOnlyList<string?> palette = _groupOrder
            .Concat(OptionLists.CardColors.Select(option => option.Value))
            .ToList();
        var shown = new List<GroupViewModel>();
        foreach ((string? color, IReadOnlyList<int> indices) in CardGrouping.Arrange(colors, palette))
        {
            GroupViewModel group = GetGroup(color);
            group.SetItems(indices.Select(index => Items[index]).ToList());
            shown.Add(group);
        }

        for (int index = Groups.Count - 1; index >= 0; index--)
        {
            if (!shown.Contains(Groups[index]))
            {
                Groups.RemoveAt(index);
            }
        }

        for (int index = 0; index < shown.Count; index++)
        {
            int current = Groups.IndexOf(shown[index]);
            if (current < 0)
            {
                Groups.Insert(index, shown[index]);
            }
            else if (current != index)
            {
                Groups.Move(current, index);
            }
        }

        CommandManager.InvalidateRequerySuggested();
    }

    public string DetailsToggleText => _detailsExpanded ? "Hide details ▴" : "Details ▾";

    private ICommand? _toggleDetailsCommand;

    public ICommand ToggleDetailsCommand =>
        _toggleDetailsCommand ??= new RelayCommand(_ => DetailsExpanded = !DetailsExpanded);

    /// <summary>The latest result of anything, including moves. Shown as the tooltip of Details.</summary>
    public string Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    /// <summary>
    /// A result of something done in this window, or a problem with the settings. Shown under Details, and gone
    /// after a while. Moves are left out: they are seen on the moved window.
    /// </summary>
    public string? Notice
    {
        get => _notice;
        private set
        {
            if (Set(ref _notice, value))
            {
                Raise(nameof(HasNotice));
            }
        }
    }

    public bool HasNotice => !string.IsNullOrEmpty(_notice);

    private void ClearNotice()
    {
        _noticeTimer.Stop();
        Notice = null;
    }

    /// <summary>Turning this on starts the app without administrator rights. That is a separate choice.</summary>
    public bool StartWithWindows
    {
        get => CurrentStartupMode() != StartupMode.Off;
        set => _ = ChangeStartupAsync(value ? StartupMode.Normal : StartupMode.Off);
    }

    public bool StartAsAdministrator
    {
        get => CurrentStartupMode() == StartupMode.Administrator;
        set => _ = ChangeStartupAsync(value ? StartupMode.Administrator : StartupMode.Normal);
    }

    /// <summary>Stays available while it is on, so it can always be turned off.</summary>
    public bool CanChangeStartAsAdministrator => StartupRegistration.CanStartAsAdministrator || StartAsAdministrator;

    public bool ShowProtectedFolderNote => !StartupRegistration.CanStartAsAdministrator;

    public string ProtectedFolderNote => StartupRegistration.NeedsProtectedFolder;

    /// <summary>Reads Windows each time, so outside changes show here.</summary>
    private static StartupMode CurrentStartupMode()
    {
        try
        {
            return StartupRegistration.CurrentMode();
        }
        catch (Exception ex)
        {
            PaneKeys.AppLog.Write(ex.ToString());
            return StartupMode.Off;
        }
    }

    public bool CanRestartElevated => !StartupRegistration.IsElevated;

    public string ElevationLine => StartupRegistration.IsElevated
        ? "Running as administrator, so shortcuts can move every window."
        : "Not running as administrator. Windows of apps that run as administrator cannot be moved.";

    private bool _changingStartup;

    private async Task ChangeStartupAsync(StartupMode mode)
    {
        if (_changingStartup)
        {
            return;
        }

        _changingStartup = true;
        Status = "Changing how PaneKeys starts. Windows may ask for administrator approval.";
        try
        {
            (StartupChange result, string? error) = await Task.Run(() =>
            {
                StartupChange change = StartupRegistration.Request(mode, out string? message);
                return (change, message);
            });

            Status = result switch
            {
                StartupChange.Done when mode == StartupMode.Normal =>
                    "PaneKeys will start in the tray when you sign in.",
                StartupChange.Done when mode == StartupMode.Administrator =>
                    "PaneKeys will start in the tray as administrator when you sign in.",
                StartupChange.Done =>
                    "PaneKeys will no longer start when you sign in.",
                StartupChange.Cancelled =>
                    "The sign-in setting was not changed, because the administrator prompt was cancelled.",
                _ => "Could not change the sign-in setting. " + error
            };

            if (result == StartupChange.Done)
            {
                // The checkboxes show it.
                ClearNotice();
            }
            else
            {
                Report(Status);
            }

            if (result == StartupChange.Failed)
            {
                PaneKeys.AppLog.Write("Sign-in setting failed: " + error);
            }
        }
        catch (Exception ex)
        {
            Report("Could not change the sign-in setting. " + ex.Message);
            PaneKeys.AppLog.Write(ex.ToString());
        }
        finally
        {
            _changingStartup = false;
            Raise(nameof(StartWithWindows));
            Raise(nameof(StartAsAdministrator));
            Raise(nameof(CanChangeStartAsAdministrator));
        }
    }

    public void Rebind() => PersistAndBind();

    public void Flush()
    {
        _saveTimer.Stop();
        PersistAndBind();
    }

    /// <summary>Shows a message under Details.</summary>
    /// <param name="stay">Keeps it until the next one, for problems that happen when nobody may be looking.</param>
    public void Report(string message, bool stay = false)
    {
        Status = message;
        Notice = message;
        _noticeTimer.Stop();
        if (!stay)
        {
            _noticeTimer.Start();
        }
    }

    /// <summary>Runs a shortcut once, then keeps a held Grow or Shrink going when that is turned on.</summary>
    public void Execute(Guid id)
    {
        _holdRepeater.Stop();
        ShortcutItemViewModel? item = Items.FirstOrDefault(candidate => candidate.Id == id);
        if (item is null || !item.Enabled)
        {
            return;
        }

        try
        {
            ShortcutItem shortcut = item.ToItem();
            bool canContinue = Show(_placement.ApplyToForeground(shortcut));
            if (canContinue
                && _resizeSettings.RepeatWhileHeld
                && shortcut.Action is ShortcutActionKind.Grow or ShortcutActionKind.Shrink)
            {
                _holdRepeater.Start(shortcut.Hotkey, _resizeSettings.HoldDelayMs, () => Repeat(shortcut));
            }
        }
        catch (Exception ex)
        {
            ReportMoveFailure(ex);
        }
    }

    private bool Repeat(ShortcutItem shortcut)
    {
        try
        {
            return _placement.RepeatOnForeground(shortcut) is { } result && Show(result);
        }
        catch (Exception ex)
        {
            ReportMoveFailure(ex);
            return false;
        }
    }

    /// <summary>Shows a result. Returns false when repeating the shortcut would change nothing more.</summary>
    private bool Show(PlacementResult result)
    {
        Status = result.Message;
        if (!result.Success)
        {
            PaneKeys.AppLog.Write(result.Message);
        }

        return result.Success && !result.AtLimit;
    }

    private void ReportMoveFailure(Exception ex)
    {
        Status = "Could not move the window. " + ex.Message;
        PaneKeys.AppLog.Write(ex.ToString());
    }

    private ShortcutItemViewModel Track(ShortcutItemViewModel item)
    {
        item.UserEdited += SchedulePersist;
        item.PropertyChanged += OnItemPropertyChanged;
        return item;
    }

    private void Untrack(ShortcutItemViewModel item)
    {
        item.UserEdited -= SchedulePersist;
        item.PropertyChanged -= OnItemPropertyChanged;
    }

    private void OnItemPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShortcutItemViewModel.Color) && !_loading)
        {
            RebuildGroups();
            if (sender is ShortcutItemViewModel item)
            {
                GetGroup(item.Color).IsExpanded = true;
            }
        }
    }

    private void SchedulePersist()
    {
        if (_loading)
        {
            return;
        }

        _saveTimer.Stop();
        _saveTimer.Start();
    }

    /// <summary>The new card can be below the visible part of the list, so the window scrolls to it.</summary>
    public event Action<ShortcutItemViewModel>? CardAdded;

    private void AddItem()
    {
        if (Items.Count >= ShortcutCatalog.MaxShortcuts)
        {
            Report($"The list holds {ShortcutCatalog.MaxShortcuts} shortcuts.");
            return;
        }

        var item = new ShortcutItem
        {
            Name = "New size",
            Enabled = true,
            Hotkey = NextHotkey(),
            Action = ShortcutActionKind.ResizeAndPlace,
            Width = 1280,
            Height = 800,
            Horizontal = HorizontalPlacement.Center,
            Vertical = VerticalPlacement.Bottom
        };
        ShortcutItemViewModel card = Track(new ShortcutItemViewModel(item, _resizeSettings, ColorSettings));
        Items.Add(card);
        RebuildGroups();
        GetGroup(null).IsExpanded = true;
        Raise(nameof(HasNoItems));
        _saveTimer.Stop();
        PersistAndBind();
        CardAdded?.Invoke(card);
    }

    private void RemoveItem(ShortcutItemViewModel item)
    {
        Untrack(item);
        Items.Remove(item);
        RebuildGroups();
        Raise(nameof(HasNoItems));
        _saveTimer.Stop();
        PersistAndBind();
    }

    /// <summary>A shortcut that no card has and that Windows accepts now.</summary>
    private HotkeyGesture NextHotkey()
    {
        foreach (int key in ShortcutCatalog.SuggestedKeys)
        {
            var gesture = new HotkeyGesture { Windows = true, Alt = true, VirtualKey = key };
            if (Items.All(item => !item.Hotkey.Equals(gesture)) && _hotkeys.IsFree(gesture))
            {
                return gesture;
            }
        }

        return new HotkeyGesture { Windows = true, Control = true, Alt = true, VirtualKey = 0x31 };
    }

    private void SaveConfig(List<ShortcutItem> items) => _store.Save(BuildConfig(items));

    private AppConfig BuildConfig(List<ShortcutItem> items)
    {
        return new AppConfig
        {
            Version = AppConfig.CurrentVersion,
            Items = items,
            DetailsExpanded = _detailsExpanded,
            ResizeStepPercent = _resizeSettings.Percent,
            RepeatWhileHeld = _resizeSettings.RepeatWhileHeld,
            HoldDelayMs = _resizeSettings.HoldDelayMs,
            ColorStrength = ColorSettings.Strength,
            DarkMode = ColorSettings.Dark,
            Groups = _groups.Values
                .Select(group => group.ToSettings())
                .Where(settings => _groupOrder.Contains(settings.Color) || settings.Name is not null || settings.Collapsed)
                .OrderBy(settings => _groupOrder.Contains(settings.Color) ? _groupOrder.IndexOf(settings.Color) : int.MaxValue)
                .ToList()
        };
    }

    /// <summary>
    /// Saves the settings and registers the shortcuts. The shortcuts work even when saving fails.
    /// Returns false in that case.
    /// </summary>
    private bool PersistAndBind()
    {
        if (_loading)
        {
            return true;
        }

        List<ShortcutItem> items = Items.Select(item => item.ToItem()).ToList();
        string? saveError = null;
        try
        {
            SaveConfig(items);
        }
        catch (Exception ex)
        {
            saveError = "Could not save the shortcuts. " + ex.Message;
            Report(saveError, stay: true);
            PaneKeys.AppLog.Write(ex.ToString());
        }

        if (!_hotkeys.IsAttached)
        {
            return saveError is null;
        }

        Dictionary<Guid, string> errors = ShortcutCatalog.Validate(items);
        var bindings = new List<HotkeyBinding>();
        foreach (ShortcutItem item in items)
        {
            if (item.Enabled && !errors.ContainsKey(item.Id))
            {
                bindings.Add(new HotkeyBinding(item.Id, item.Hotkey));
            }
        }

        IReadOnlyList<HotkeyBindResult> results = _hotkeys.Replace(bindings);
        foreach (ShortcutItemViewModel view in Items)
        {
            if (!view.Enabled)
            {
                view.Error = null;
                continue;
            }

            if (errors.TryGetValue(view.Id, out string? error))
            {
                view.Error = error;
                continue;
            }

            string? registrationError = null;
            foreach (HotkeyBindResult result in results)
            {
                if (result.ItemId == view.Id)
                {
                    registrationError = result.Error;
                    break;
                }
            }

            view.Error = registrationError;
        }

        int active = results.Count(result => result.Registered);
        if (!_loggedFirstBind)
        {
            _loggedFirstBind = true;
            PaneKeys.AppLog.Write($"Registered {active} of {bindings.Count} shortcuts.");
        }

        int problems = Items.Count(view => view.Enabled && !string.IsNullOrEmpty(view.Error));
        string status = problems == 0
            ? $"{active} {(active == 1 ? "shortcut" : "shortcuts")} active."
            : $"{active} {(active == 1 ? "shortcut" : "shortcuts")} active. {problems} {(problems == 1 ? "needs" : "need")} attention.";

        if (saveError is not null)
        {
            status = saveError + " " + status;
        }

        if (!_announcedWarning && _loadWarning is not null)
        {
            _announcedWarning = true;
            Report(_loadWarning + " " + status, stay: true);
        }
        else
        {
            Status = status;
        }

        return saveError is null;
    }
}

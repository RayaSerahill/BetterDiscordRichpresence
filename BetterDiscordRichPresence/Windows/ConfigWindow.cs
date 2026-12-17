using System;
using System.Numerics;
using System.Threading.Tasks;
using BetterDiscordRichPresence.Services;
using Dalamud.Interface.Windowing;
using Dalamud.Bindings.ImGui;

namespace BetterDiscordRichPresence.Windows
{
    public class ConfigWindow : Window, IDisposable
    {
        private static readonly Vector4 WarningColor = new(0.95f, 0.7f, 0.25f, 1f);
        private static readonly Vector4 ButtonNoteColor = new(0.7f, 0.7f, 0.7f, 1f);
        private static readonly ZoneVisibility[] ZoneVisibilityOptions =
        {
            ZoneVisibility.Show,
            ZoneVisibility.HideLocation,
            ZoneVisibility.HidePresence,
        };

        private readonly Plugin plugin;
        private readonly Configuration configuration;
        private Task<WidgetUpdateResult>? widgetUpdateTask;
        private string widgetUpdateStatus = string.Empty;
        private bool? widgetUpdateSucceeded;
        private bool developerSettingsVisible;
        private bool selectDebugTab;

        public ConfigWindow(Plugin plugin)
            : base("BetterDiscordRichPresence Settings###BDRP_Config")
        {
            Size = new Vector2(700, 650);
            SizeCondition = ImGuiCond.FirstUseEver;

            this.plugin = plugin;
            configuration = plugin.Configuration;
        }

        public void Dispose() { }

        public override void Draw()
        {
            PollWidgetUpdate();

            if (!ImGui.BeginTabBar("SettingsTabs"))
                return;

            DrawTab("General", DrawGeneralSettings);
            DrawTab("Buttons", DrawButtonSettings);
            DrawTab("Zones", DrawZoneSettings);
            DrawTab("Characters", DrawCharacterSettings);
            DrawTab("Widget", DrawWidgetSettings);

            var debugTabFlags = selectDebugTab ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
            if (ImGui.BeginTabItem("Debug", debugTabFlags))
            {
                selectDebugTab = false;
                ImGui.Spacing();
                DrawDebugSettings();
                ImGui.EndTabItem();
            }

            ImGui.EndTabBar();
        }

        private static void DrawTab(string label, Action drawContents)
        {
            if (!ImGui.BeginTabItem(label))
                return;

            ImGui.Spacing();
            drawContents();
            ImGui.EndTabItem();
        }

        // The Debug tab is always there for the Discord connection. /drp debug opens it and adds
        // the settings only a developer should touch.
        internal void ShowDebugTab()
        {
            developerSettingsVisible = true;
            selectDebugTab = true;
            IsOpen = true;
        }

        private void DrawGeneralSettings()
        {
            var presenceEnabled = configuration.PresenceEnabled;
            if (ImGui.Checkbox("Show rich presence", ref presenceEnabled))
                plugin.SetPresenceEnabled(presenceEnabled);
            ImGui.SameLine(); ImGui.TextDisabled("/drp on, off or toggle");

            ImGui.Spacing();

            if (!ImGui.BeginTable("bd_general_table", 2, ImGuiTableFlags.SizingStretchProp))
                return;

            ImGui.TableSetupColumn("Label", ImGuiTableColumnFlags.WidthFixed, 100f);
            ImGui.TableSetupColumn("Value");

            DrawStatusTextField(
                "Upper line",
                "##bd_status_details",
                () => configuration.StatusDetails,
                value => configuration.StatusDetails = value);
            DrawStatusTextField(
                "Lower line",
                "##bd_status_state",
                () => configuration.StatusState,
                value => configuration.StatusState = value);

            ImGui.TableNextRow();
            ImGui.TableSetColumnIndex(1);
            ImGui.TextDisabled("Placeholders: {CharacterName}, {PartySize}, {Location}");

            ImGui.TableNextRow();
            ImGui.TableSetColumnIndex(0);
            ImGui.AlignTextToFramePadding();
            ImGui.Text("Image URL");

            ImGui.TableSetColumnIndex(1);
            ImGui.SetNextItemWidth(-1);
            var imageUrl = configuration.ImageUrl ?? string.Empty;
            if (ImGui.InputText("##bd_image_url", ref imageUrl, 512))
                UpdateConfig(() => configuration.ImageUrl = imageUrl);

            ImGui.EndTable();
        }

        private void DrawStatusTextField(
            string label,
            string id,
            Func<string> getValue,
            Action<string> setValue)
        {
            ImGui.TableNextRow();
            ImGui.TableSetColumnIndex(0);
            ImGui.AlignTextToFramePadding();
            ImGui.Text(label);

            ImGui.TableSetColumnIndex(1);
            ImGui.SetNextItemWidth(-1);
            var value = getValue() ?? string.Empty;
            if (ImGui.InputText(id, ref value, 512))
                UpdateConfig(() =>
                {
                    setValue(value);
                    plugin.UpdateRichPresence();
                });
        }

        private void DrawButtonSettings()
        {
            if (ImGui.BeginTable("bd_buttons_table", 4, ImGuiTableFlags.SizingStretchProp))
            {
                ImGui.TableSetupColumn("##bd_button_name", ImGuiTableColumnFlags.WidthFixed, 70f);
                ImGui.TableSetupColumn("On", ImGuiTableColumnFlags.WidthFixed, 34f);
                ImGui.TableSetupColumn("Text", ImGuiTableColumnFlags.WidthStretch, 1f);
                ImGui.TableSetupColumn("Link", ImGuiTableColumnFlags.WidthStretch, 2f);
                ImGui.TableHeadersRow();

                // Button 1
                ImGui.TableNextRow();
                ImGui.TableSetColumnIndex(0);
                ImGui.AlignTextToFramePadding();
                ImGui.Text("Button 1");

                ImGui.TableSetColumnIndex(1);
                var canEnable1 = configuration.IsPrimaryButtonConfigured();
                var isEnabled1 = canEnable1 && configuration.Enabled;
                if (!canEnable1)
                    ImGui.BeginDisabled();

                if (ImGui.Checkbox("##bd_enabled1", ref isEnabled1))
                    UpdateConfig(() => configuration.Enabled = isEnabled1);

                if (!canEnable1)
                    ImGui.EndDisabled();

                ImGui.TableSetColumnIndex(2);
                ImGui.SetNextItemWidth(-1);
                var text1 = configuration.Text ?? string.Empty;
                if (ImGui.InputText("##bd_text1", ref text1, 512))
                    UpdateConfig(() => configuration.Text = text1);

                ImGui.TableSetColumnIndex(3);
                ImGui.SetNextItemWidth(-1);
                var link1 = configuration.Link ?? string.Empty;
                if (ImGui.InputText("##bd_link1", ref link1, 512))
                    UpdateConfig(() => configuration.Link = link1);

                // Button 2
                ImGui.TableNextRow();
                ImGui.TableSetColumnIndex(0);
                ImGui.AlignTextToFramePadding();
                ImGui.Text("Button 2");

                ImGui.TableSetColumnIndex(1);
                var canEnable2 = configuration.IsSecondaryButtonConfigured();
                var isEnabled2 = canEnable2 && configuration.Enabled2;
                if (!canEnable2)
                    ImGui.BeginDisabled();

                if (ImGui.Checkbox("##bd_enabled2", ref isEnabled2))
                    UpdateConfig(() => configuration.Enabled2 = isEnabled2);

                if (!canEnable2)
                    ImGui.EndDisabled();

                ImGui.TableSetColumnIndex(2);
                ImGui.SetNextItemWidth(-1);
                var text2 = configuration.Text2 ?? string.Empty;
                if (ImGui.InputText("##bd_text2", ref text2, 512))
                    UpdateConfig(() => configuration.Text2 = text2);

                ImGui.TableSetColumnIndex(3);
                ImGui.SetNextItemWidth(-1);
                var link2 = configuration.Link2 ?? string.Empty;
                if (ImGui.InputText("##bd_link2", ref link2, 512))
                    UpdateConfig(() => configuration.Link2 = link2);

                ImGui.EndTable();
            }

            DrawButtonFeedback(1, configuration.Text, configuration.Link);
            DrawButtonFeedback(2, configuration.Text2, configuration.Link2);
        }

        // Says why a button will not show up in Discord, or what its link is sent as when https://
        // had to be added to it. A button with nothing filled in is simply not in use.
        private static void DrawButtonFeedback(int number, string? text, string? link)
        {
            if (string.IsNullOrWhiteSpace(text) && string.IsNullOrWhiteSpace(link))
                return;

            var problem = PresenceButtonFactory.Validate(text, link, out var normalizedLink);
            if (problem != PresenceButtonProblem.None)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, WarningColor);
                ImGui.TextWrapped($"Button {number} is not shown: {PresenceButtonFactory.Describe(problem)}.");
                ImGui.PopStyleColor();
                return;
            }

            if (string.Equals(normalizedLink, link?.Trim(), StringComparison.Ordinal))
                return;

            ImGui.PushStyleColor(ImGuiCol.Text, ButtonNoteColor);
            ImGui.TextWrapped($"Button {number} will open {normalizedLink}");
            ImGui.PopStyleColor();
        }

        private void DrawZoneSettings()
        {
            ImGui.AlignTextToFramePadding();
            ImGui.Text("Hidden locations show as");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(-1);
            var hiddenLocationText = configuration.HiddenLocationText ?? string.Empty;
            if (ImGui.InputText("##bd_hidden_location_text", ref hiddenLocationText, 128))
                UpdateZoneConfig(() => configuration.HiddenLocationText = hiddenLocationText);

            if (ImGui.Button("Add zone"))
                UpdateConfig(() => configuration.ZoneImages.Add(new ZoneImage()));

            if (configuration.ZoneImages.Count == 0)
                return;

            if (!ImGui.BeginTable("bd_zone_images_table", 5, ImGuiTableFlags.SizingStretchProp))
                return;

            // The two text columns share whatever width the fixed ones leave, so the table
            // fits the window instead of running past its edge. They need a set weight: without
            // one ImGui weighs them by their contents every frame, and inputs that fill their
            // column make that drift until one column has eaten the other.
            ImGui.TableSetupColumn("On", ImGuiTableColumnFlags.WidthFixed, 34f);
            ImGui.TableSetupColumn("Zone", ImGuiTableColumnFlags.WidthStretch, 1f);
            ImGui.TableSetupColumn("Image URL", ImGuiTableColumnFlags.WidthStretch, 1f);
            ImGui.TableSetupColumn("Visibility", ImGuiTableColumnFlags.WidthFixed, 130f);
            ImGui.TableSetupColumn("##bd_zone_remove", ImGuiTableColumnFlags.WidthFixed, 65f);
            ImGui.TableHeadersRow();

            for (var i = 0; i < configuration.ZoneImages.Count; i++)
            {
                var zone = configuration.ZoneImages[i];
                ImGui.TableNextRow();

                ImGui.TableSetColumnIndex(0);
                var zoneEnabled = zone.Enabled;
                if (ImGui.Checkbox($"##zone_enabled_{i}", ref zoneEnabled))
                    UpdateZoneConfig(() => configuration.ZoneImages[i].Enabled = zoneEnabled);

                ImGui.TableSetColumnIndex(1);
                ImGui.SetNextItemWidth(-1);
                var area = zone.Area ?? string.Empty;
                if (ImGui.InputText($"##zone_area_{i}", ref area, 100))
                    UpdateZoneConfig(() => configuration.ZoneImages[i].Area = area);

                ImGui.TableSetColumnIndex(2);
                ImGui.SetNextItemWidth(-1);
                var url = zone.ImageUrl ?? string.Empty;
                if (ImGui.InputText($"##zone_url_{i}", ref url, 100))
                    UpdateZoneConfig(() => configuration.ZoneImages[i].ImageUrl = url);

                ImGui.TableSetColumnIndex(3);
                ImGui.SetNextItemWidth(-1);
                if (ImGui.BeginCombo($"##zone_visibility_{i}", DescribeZoneVisibility(zone.Visibility)))
                {
                    foreach (var visibility in ZoneVisibilityOptions)
                    {
                        if (ImGui.Selectable(DescribeZoneVisibility(visibility), visibility == zone.Visibility))
                            UpdateZoneConfig(() => configuration.ZoneImages[i].Visibility = visibility);
                    }

                    ImGui.EndCombo();
                }

                ImGui.TableSetColumnIndex(4);
                if (ImGui.Button($"Remove##zone_remove_{i}"))
                {
                    UpdateZoneConfig(() => configuration.ZoneImages.RemoveAt(i));
                    break;
                }
            }

            ImGui.EndTable();
        }

        private static string DescribeZoneVisibility(ZoneVisibility visibility)
            => visibility switch
            {
                ZoneVisibility.HideLocation => "Hide location",
                ZoneVisibility.HidePresence => "Hide presence",
                _ => "Show",
            };

        private void DrawCharacterSettings()
        {
            configuration.Characters ??= new();

            ImGui.TextDisabled("A hidden character sends nothing to Discord.");
            DrawCurrentCharacterVisibility();

            var hideUnlisted = configuration.HideUnlistedCharacters;
            if (ImGui.Checkbox("Hide characters that are not listed", ref hideUnlisted))
                UpdateCharacterConfig(() => configuration.HideUnlistedCharacters = hideUnlisted);

            if (configuration.Characters.Count == 0)
                return;

            if (!ImGui.BeginTable("bd_characters_table", 4, ImGuiTableFlags.SizingStretchProp))
                return;

            ImGui.TableSetupColumn("Character", ImGuiTableColumnFlags.WidthStretch, 1f);
            ImGui.TableSetupColumn("World", ImGuiTableColumnFlags.WidthStretch, 1f);
            ImGui.TableSetupColumn("Visibility", ImGuiTableColumnFlags.WidthFixed, 130f);
            ImGui.TableSetupColumn("##bd_character_remove", ImGuiTableColumnFlags.WidthFixed, 65f);
            ImGui.TableHeadersRow();

            for (var i = 0; i < configuration.Characters.Count; i++)
            {
                var entry = configuration.Characters[i];
                ImGui.TableNextRow();

                ImGui.TableSetColumnIndex(0);
                ImGui.AlignTextToFramePadding();
                ImGui.Text(entry.Name);

                ImGui.TableSetColumnIndex(1);
                ImGui.AlignTextToFramePadding();
                ImGui.Text(plugin.GetWorldName(entry.HomeWorldId));

                ImGui.TableSetColumnIndex(2);
                ImGui.SetNextItemWidth(-1);
                if (ImGui.BeginCombo($"##character_visibility_{i}", DescribeCharacterVisibility(entry.Hidden)))
                {
                    if (ImGui.Selectable(DescribeCharacterVisibility(false), !entry.Hidden))
                        UpdateCharacterConfig(() => entry.Hidden = false);

                    if (ImGui.Selectable(DescribeCharacterVisibility(true), entry.Hidden))
                        UpdateCharacterConfig(() => entry.Hidden = true);

                    ImGui.EndCombo();
                }

                ImGui.TableSetColumnIndex(3);
                if (ImGui.Button($"Remove##character_remove_{i}"))
                {
                    UpdateCharacterConfig(() => configuration.Characters.RemoveAt(i));
                    break;
                }
            }

            ImGui.EndTable();
        }

        // Says whether the character being played is shown or hidden right now, with a button to
        // flip it. The button lists the character when it is not on the list yet.
        private void DrawCurrentCharacterVisibility()
        {
            var current = plugin.GetCurrentCharacter();
            if (current == null)
            {
                ImGui.TextDisabled("Not logged in.");
                return;
            }

            var character = current.Value;
            var hidden = configuration.IsCharacterHidden(character.Name, character.HomeWorldId);
            var worldName = plugin.GetWorldName(character.HomeWorldId);

            ImGui.AlignTextToFramePadding();
            if (hidden)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, WarningColor);
                ImGui.Text($"{character.Name} ({worldName}) is hidden");
                ImGui.PopStyleColor();
            }
            else
            {
                ImGui.Text($"{character.Name} ({worldName}) is shown");
            }

            ImGui.SameLine();
            if (ImGui.Button(hidden ? "Show this character" : "Hide this character"))
                plugin.SetCharacterHidden(character, !hidden);
        }

        private static string DescribeCharacterVisibility(bool hidden)
            => hidden ? "Hidden" : "Shown";

        private void DrawWidgetSettings()
        {
            var allFieldsComplete = configuration.IsWidgetConfigured();
            var characterAllowed = plugin.IsCurrentCharacterAllowedForWidget();
            var characterHidden = plugin.IsCurrentCharacterHidden();
            var canUpdate = allFieldsComplete && characterAllowed && !characterHidden && widgetUpdateTask == null;

            if (!canUpdate)
                ImGui.BeginDisabled();

            if (ImGui.Button("Update widget"))
            {
                widgetUpdateStatus = "Updating widget...";
                widgetUpdateSucceeded = null;
                widgetUpdateTask = plugin.UpdateWidgetAsync();
            }

            if (!canUpdate)
                ImGui.EndDisabled();

            ImGui.SameLine();
            if (ImGui.Button("Placeholders"))
                plugin.OpenPlaceholderWindow();

            ImGui.SameLine();
            if (ImGui.Button("Setup guide"))
                plugin.OpenGuideWindow();

            ImGui.SameLine();
            if (widgetUpdateTask != null)
                ImGui.TextDisabled("Sending...");
            else if (!allFieldsComplete)
                ImGui.TextDisabled("Fill in every field first.");
            else if (characterHidden)
                ImGui.TextDisabled("This character is hidden.");
            else if (!characterAllowed)
                ImGui.TextDisabled("This character does not match the filter.");
            else
                ImGui.TextDisabled("Updates on its own every 24 hours.");

            if (!string.IsNullOrEmpty(widgetUpdateStatus))
            {
                var statusColor = widgetUpdateSucceeded switch
                {
                    true => new Vector4(0.3f, 0.85f, 0.4f, 1f),
                    false => new Vector4(0.95f, 0.35f, 0.3f, 1f),
                    _ => new Vector4(0.7f, 0.7f, 0.7f, 1f),
                };

                ImGui.PushStyleColor(ImGuiCol.Text, statusColor);
                ImGui.TextWrapped(widgetUpdateStatus);
                ImGui.PopStyleColor();
            }

            ImGui.Spacing();

            if (ImGui.BeginTable("bd_widget_filter", 2, ImGuiTableFlags.SizingStretchProp))
            {
                ImGui.TableSetupColumn("Field", ImGuiTableColumnFlags.WidthFixed, 160f);
                ImGui.TableSetupColumn("Value");
                DrawWidgetField(
                    "Only for character",
                    "##bd_widget_character_name_filter",
                    () => configuration.WidgetCharacterNameFilter,
                    value => configuration.WidgetCharacterNameFilter = value,
                    hint: "Any character");
                ImGui.EndTable();
            }

            if (ImGui.CollapsingHeader("Bot", ImGuiTreeNodeFlags.DefaultOpen))
                DrawWidgetBotInformation();

            if (ImGui.CollapsingHeader("Content", ImGuiTreeNodeFlags.DefaultOpen))
                DrawWidgetContent();

            if (ImGui.CollapsingHeader("Stats", ImGuiTreeNodeFlags.DefaultOpen))
                DrawWidgetStats();
        }

        private void DrawWidgetBotInformation()
        {
            if (!ImGui.BeginTable("bd_widget_credentials", 2, ImGuiTableFlags.SizingStretchProp))
                return;

            ImGui.TableSetupColumn("Field", ImGuiTableColumnFlags.WidthFixed, 160f);
            ImGui.TableSetupColumn("Value");

            DrawWidgetField(
                "Application ID",
                "##bd_widget_application_id",
                () => configuration.WidgetApplicationId,
                value => configuration.WidgetApplicationId = value);
            DrawWidgetField(
                "Bot Token",
                "##bd_widget_bot_token",
                () => configuration.WidgetBotToken,
                value => configuration.WidgetBotToken = value,
                ImGuiInputTextFlags.Password);
            DrawWidgetField(
                "User ID",
                "##bd_widget_user_id",
                () => configuration.WidgetUserId,
                value => configuration.WidgetUserId = value);

            ImGui.EndTable();
        }

        private void DrawWidgetContent()
        {
            if (!ImGui.BeginTable("bd_widget_content", 2, ImGuiTableFlags.SizingStretchProp))
                return;

            ImGui.TableSetupColumn("Field", ImGuiTableColumnFlags.WidthFixed, 160f);
            ImGui.TableSetupColumn("Value");

            DrawWidgetField("Title", "##bd_widget_title", () => configuration.WidgetTitle, value => configuration.WidgetTitle = value);
            DrawWidgetField("Description", "##bd_widget_description", () => configuration.WidgetDescription, value => configuration.WidgetDescription = value);
            DrawWidgetField("Description 2", "##bd_widget_description_2", () => configuration.WidgetDescription2, value => configuration.WidgetDescription2 = value);
            DrawWidgetField("Description 3", "##bd_widget_description_3", () => configuration.WidgetDescription3, value => configuration.WidgetDescription3 = value);
            DrawWidgetField("Mini Profile Text", "##bd_widget_mini_profile", () => configuration.WidgetMiniProfileText, value => configuration.WidgetMiniProfileText = value);
            DrawWidgetField("Main Image URL", "##bd_widget_main_image", () => configuration.WidgetMainImageUrl, value => configuration.WidgetMainImageUrl = value);
            DrawWidgetField("Profile Icon URL", "##bd_widget_profile_icon", () => configuration.WidgetProfileIconUrl, value => configuration.WidgetProfileIconUrl = value);

            ImGui.EndTable();
        }

        private void DrawWidgetStats()
        {
            if (!ImGui.BeginTable("bd_widget_stats", 3, ImGuiTableFlags.SizingStretchProp))
                return;

            ImGui.TableSetupColumn("##bd_widget_stat_name", ImGuiTableColumnFlags.WidthFixed, 160f);
            ImGui.TableSetupColumn("Value", ImGuiTableColumnFlags.WidthStretch, 1f);
            ImGui.TableSetupColumn("Label", ImGuiTableColumnFlags.WidthStretch, 1f);
            ImGui.TableHeadersRow();

            DrawWidgetStat(1, () => configuration.WidgetStat1Value, value => configuration.WidgetStat1Value = value, () => configuration.WidgetStat1Label, value => configuration.WidgetStat1Label = value);
            DrawWidgetStat(2, () => configuration.WidgetStat2Value, value => configuration.WidgetStat2Value = value, () => configuration.WidgetStat2Label, value => configuration.WidgetStat2Label = value);
            DrawWidgetStat(3, () => configuration.WidgetStat3Value, value => configuration.WidgetStat3Value = value, () => configuration.WidgetStat3Label, value => configuration.WidgetStat3Label = value);
            DrawWidgetStat(4, () => configuration.WidgetStat4Value, value => configuration.WidgetStat4Value = value, () => configuration.WidgetStat4Label, value => configuration.WidgetStat4Label = value);
            DrawWidgetStat(5, () => configuration.WidgetStat5Value, value => configuration.WidgetStat5Value = value, () => configuration.WidgetStat5Label, value => configuration.WidgetStat5Label = value);
            DrawWidgetStat(6, () => configuration.WidgetStat6Value, value => configuration.WidgetStat6Value = value, () => configuration.WidgetStat6Label, value => configuration.WidgetStat6Label = value);

            ImGui.EndTable();
        }

        private void DrawWidgetStat(
            int number,
            Func<string> getValue,
            Action<string> setValue,
            Func<string> getLabel,
            Action<string> setLabel)
        {
            ImGui.TableNextRow();
            ImGui.TableSetColumnIndex(0);
            ImGui.AlignTextToFramePadding();
            ImGui.Text($"Stat {number}");

            ImGui.TableSetColumnIndex(1);
            DrawWidgetInput($"##bd_widget_stat_{number}_value", getValue, setValue);

            ImGui.TableSetColumnIndex(2);
            DrawWidgetInput($"##bd_widget_stat_{number}_label", getLabel, setLabel);
        }

        private void DrawWidgetField(
            string label,
            string id,
            Func<string> getValue,
            Action<string> setValue,
            ImGuiInputTextFlags flags = ImGuiInputTextFlags.None,
            string? hint = null)
        {
            ImGui.TableNextRow();
            ImGui.TableSetColumnIndex(0);
            ImGui.AlignTextToFramePadding();
            ImGui.Text(label);

            ImGui.TableSetColumnIndex(1);
            DrawWidgetInput(id, getValue, setValue, flags, hint);
        }

        private void DrawWidgetInput(
            string id,
            Func<string> getValue,
            Action<string> setValue,
            ImGuiInputTextFlags flags = ImGuiInputTextFlags.None,
            string? hint = null)
        {
            ImGui.SetNextItemWidth(-1);
            var value = getValue() ?? string.Empty;
            var changed = hint == null
                ? ImGui.InputText(id, ref value, 2048, flags)
                : ImGui.InputTextWithHint(id, hint, ref value, 2048, flags);

            if (!changed)
                return;

            UpdateConfig(() =>
            {
                setValue(value);
                plugin.ResetAutomaticWidgetUpdateTimer(false);
            });
        }

        private void PollWidgetUpdate()
        {
            if (widgetUpdateTask is not { IsCompleted: true })
                return;

            try
            {
                var result = widgetUpdateTask.GetAwaiter().GetResult();
                widgetUpdateSucceeded = result.Success;
                widgetUpdateStatus = result.Message;
            }
            catch (Exception ex)
            {
                Plugin.Log.Error(ex, "Failed to read the Discord widget update result.");
                widgetUpdateSucceeded = false;
                widgetUpdateStatus = $"Widget update failed: {ex.Message}";
            }
            finally
            {
                widgetUpdateTask = null;
            }
        }

        private void DrawDebugSettings()
        {
            DrawDiscordConnectionSettings();

            if (!developerSettingsVisible)
                return;

            ImGui.Separator();
            ImGui.Text("Discord Application ID");
            ImGui.SameLine();
            var discordApp = configuration.DiscordApp ?? string.Empty;
            if (ImGui.InputText("##bd_discord_app", ref discordApp, 512))
                UpdateConfig(() => configuration.DiscordApp = discordApp);

            ImGui.Spacing();
            var rpcBridgeEnabled = configuration.RPCBridgeEnabled;
            if (ImGui.Checkbox("Enable Wine RPC Bridge on Linux/Wine", ref rpcBridgeEnabled))
                UpdateConfig(() => configuration.RPCBridgeEnabled = rpcBridgeEnabled);

            ImGui.TextDisabled("Needed when XIVLauncher runs through Wine and Discord runs natively on Linux.");

            ImGui.Separator();
            DrawAutomaticWidgetUpdateDebug();
        }

        private void DrawDiscordConnectionSettings()
        {
            var debugLogging = configuration.DiscordDebugLogging;
            if (ImGui.Checkbox("Log Discord connection", ref debugLogging))
                plugin.SetDiscordDebugLogging(debugLogging);

            ImGui.TextDisabled("Pipes tried, the pipe that answered, handshake errors and disconnections go to /xllog.");

            ImGui.Spacing();
            ImGui.AlignTextToFramePadding();
            ImGui.Text("Discord IPC pipe");
            ImGui.SameLine();
            ImGui.SetNextItemWidth(150f);
            var selectedPipe = configuration.GetDiscordPipe();
            if (ImGui.BeginCombo("##bd_discord_pipe", DescribeDiscordPipeOption(selectedPipe)))
            {
                for (var pipe = Configuration.AutomaticDiscordPipe; pipe <= Configuration.HighestDiscordPipe; pipe++)
                {
                    if (ImGui.Selectable(DescribeDiscordPipeOption(pipe), pipe == selectedPipe))
                        plugin.SetDiscordPipe(pipe);
                }

                ImGui.EndCombo();
            }

            DrawHelpMarker(
                "Picking a pipe by hand may fix connection problems with Discord's new Phoenix client, " +
                "which opens more than one pipe.\n\n" +
                "The pipe you pick is tried first, then the ones after it. Automatic starts at pipe 0, " +
                "the same as IPC Pipe 0. A new pipe reconnects right away.");

            DrawDiscordConnectionStatus();
        }

        private void DrawDiscordConnectionStatus()
        {
            var status = plugin.GetDiscordConnectionStatus();

            ImGui.Text($"Connection: {DiscordService.DescribeConnection(status)}");
            if (status.State == DiscordConnectionState.NotStarted)
                ImGui.TextDisabled("Connects once rich presence is sent.");

            if (string.IsNullOrEmpty(status.LastProblem))
                return;

            ImGui.PushStyleColor(ImGuiCol.Text, WarningColor);
            ImGui.TextWrapped(status.LastProblem);
            ImGui.PopStyleColor();
        }

        private static string DescribeDiscordPipeOption(int pipe)
            => pipe == Configuration.AutomaticDiscordPipe ? "Automatic" : $"IPC Pipe {pipe}";

        private static void DrawHelpMarker(string text)
        {
            ImGui.SameLine();
            ImGui.TextDisabled("(?)");
            if (!ImGui.IsItemHovered())
                return;

            ImGui.BeginTooltip();
            ImGui.PushTextWrapPos(ImGui.GetFontSize() * 30f);
            ImGui.TextUnformatted(text);
            ImGui.PopTextWrapPos();
            ImGui.EndTooltip();
        }

        private void DrawAutomaticWidgetUpdateDebug()
        {
            var info = plugin.GetAutomaticWidgetUpdateDebugInfo();

            ImGui.Text("Automatic widget updates");
            ImGui.Text($"Status: {GetAutomaticWidgetUpdateStatus(info)}");
            ImGui.Text($"Interval: {FormatDuration(info.Interval)}");
            ImGui.Text($"Next update: {info.NextUpdateUtc:yyyy-MM-dd HH:mm:ss} UTC");
            ImGui.Text($"Time remaining: {FormatDuration(info.Remaining)}");
            ImGui.Text($"Background request: {(info.IsUpdateRunning ? "Running" : "Idle")}");
        }

        private static string GetAutomaticWidgetUpdateStatus(WidgetAutomaticUpdateDebugInfo info)
        {
            if (info.IsUpdateRunning)
                return "Updating";

            if (!info.IsLoggedIn)
                return "Paused until logged in";

            if (!info.IsWidgetConfigured)
                return "Waiting for complete widget configuration";

            if (info.IsCurrentCharacterHidden)
                return "Paused while the character is hidden";

            if (!info.IsCurrentCharacterAllowed)
                return "Paused by character filter";

            return info.Remaining <= TimeSpan.Zero
                ? "Due"
                : "Waiting";
        }

        private static string FormatDuration(TimeSpan value)
        {
            if (value < TimeSpan.Zero)
                value = TimeSpan.Zero;

            return value.TotalHours >= 1
                ? $"{(int)value.TotalHours}:{value.Minutes:D2}:{value.Seconds:D2}"
                : $"{value.Minutes:D2}:{value.Seconds:D2}";
        }

        private void UpdateConfig(Action applyChanges)
        {
            applyChanges();
            configuration.NormalizeButtonSettings();
            configuration.Save();
        }

        // Zone entries decide what Discord may see, so a change to one is sent out right away
        // instead of waiting for the next zone or party change.
        private void UpdateZoneConfig(Action applyChanges)
        {
            UpdateConfig(applyChanges);
            plugin.UpdateRichPresence();
        }

        // Who is hidden decides what Discord may see as well, so it is sent out right away too.
        private void UpdateCharacterConfig(Action applyChanges)
        {
            UpdateConfig(applyChanges);
            plugin.UpdateRichPresence();
        }
    }
}

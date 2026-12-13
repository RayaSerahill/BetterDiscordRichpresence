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
        private bool debugTabVisible;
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

            if (ImGui.BeginTabBar("SettingsTabs"))
            {
                if (ImGui.BeginTabItem("General"))
                {
                    DrawGeneralSettings();
                    ImGui.EndTabItem();
                }

                if (ImGui.BeginTabItem("Widget"))
                {
                    DrawWidgetSettings();
                    ImGui.EndTabItem();
                }

                if (debugTabVisible)
                {
                    var debugTabFlags = selectDebugTab ? ImGuiTabItemFlags.SetSelected : ImGuiTabItemFlags.None;
                    if (ImGui.BeginTabItem("Debug", debugTabFlags))
                    {
                        selectDebugTab = false;
                        DrawDebugSettings();
                        ImGui.EndTabItem();
                    }
                }

                ImGui.EndTabBar();
            }
        }

        internal void ShowDebugTab()
        {
            debugTabVisible = true;
            selectDebugTab = true;
            IsOpen = true;
        }

        private void DrawWidgetSettings()
        {
            ImGui.Spacing();
            ImGui.TextWrapped("Automatic widget updates run once every 24 hours to comply with Discord's imposed limits. Manual updates are still available for experimenting.");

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
                ImGui.TextDisabled("Sending request...");
            else if (!allFieldsComplete)
                ImGui.TextDisabled("Complete every field to enable the update.");
            else if (characterHidden)
                ImGui.TextDisabled("The current character is hidden.");
            else if (!characterAllowed)
                ImGui.TextDisabled("The current character does not match the filter.");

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

            ImGui.Separator();

            if (ImGui.CollapsingHeader("Filter", ImGuiTreeNodeFlags.DefaultOpen))
                DrawWidgetFilter();

            if (ImGui.CollapsingHeader("Bot information", ImGuiTreeNodeFlags.DefaultOpen))
                DrawWidgetBotInformation();

            if (ImGui.CollapsingHeader("Widget content", ImGuiTreeNodeFlags.DefaultOpen))
                DrawWidgetContent();
        }

        private void DrawWidgetFilter()
        {
            ImGui.TextWrapped(
                "Optional. When set, widget updates are only sent while playing the matching character.");

            if (!ImGui.BeginTable("bd_widget_filter", 2, ImGuiTableFlags.SizingStretchProp))
                return;

            ImGui.TableSetupColumn("Field", ImGuiTableColumnFlags.WidthFixed, 160f);
            ImGui.TableSetupColumn("Value");
            DrawWidgetField(
                "Character Name",
                "##bd_widget_character_name_filter",
                () => configuration.WidgetCharacterNameFilter,
                value => configuration.WidgetCharacterNameFilter = value);
            ImGui.EndTable();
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
            if (ImGui.BeginTable("bd_widget_content", 2, ImGuiTableFlags.SizingStretchProp))
            {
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

            ImGui.Text("Stats");

            if (!ImGui.BeginTable("bd_widget_stats", 2, ImGuiTableFlags.SizingStretchProp))
                return;

            ImGui.TableSetupColumn("Field", ImGuiTableColumnFlags.WidthFixed, 160f);
            ImGui.TableSetupColumn("Value");

            DrawWidgetField("Stat 1 Value", "##bd_widget_stat_1_value", () => configuration.WidgetStat1Value, value => configuration.WidgetStat1Value = value);
            DrawWidgetField("Stat 1 Label", "##bd_widget_stat_1_label", () => configuration.WidgetStat1Label, value => configuration.WidgetStat1Label = value);
            DrawWidgetField("Stat 2 Value", "##bd_widget_stat_2_value", () => configuration.WidgetStat2Value, value => configuration.WidgetStat2Value = value);
            DrawWidgetField("Stat 2 Label", "##bd_widget_stat_2_label", () => configuration.WidgetStat2Label, value => configuration.WidgetStat2Label = value);
            DrawWidgetField("Stat 3 Value", "##bd_widget_stat_3_value", () => configuration.WidgetStat3Value, value => configuration.WidgetStat3Value = value);
            DrawWidgetField("Stat 3 Label", "##bd_widget_stat_3_label", () => configuration.WidgetStat3Label, value => configuration.WidgetStat3Label = value);
            DrawWidgetField("Stat 4 Value", "##bd_widget_stat_4_value", () => configuration.WidgetStat4Value, value => configuration.WidgetStat4Value = value);
            DrawWidgetField("Stat 4 Label", "##bd_widget_stat_4_label", () => configuration.WidgetStat4Label, value => configuration.WidgetStat4Label = value);
            DrawWidgetField("Stat 5 Value", "##bd_widget_stat_5_value", () => configuration.WidgetStat5Value, value => configuration.WidgetStat5Value = value);
            DrawWidgetField("Stat 5 Label", "##bd_widget_stat_5_label", () => configuration.WidgetStat5Label, value => configuration.WidgetStat5Label = value);
            DrawWidgetField("Stat 6 Value", "##bd_widget_stat_6_value", () => configuration.WidgetStat6Value, value => configuration.WidgetStat6Value = value);
            DrawWidgetField("Stat 6 Label", "##bd_widget_stat_6_label", () => configuration.WidgetStat6Label, value => configuration.WidgetStat6Label = value);

            ImGui.EndTable();
        }

        private void DrawWidgetField(
            string label,
            string id,
            Func<string> getValue,
            Action<string> setValue,
            ImGuiInputTextFlags flags = ImGuiInputTextFlags.None)
        {
            ImGui.TableNextRow();
            ImGui.TableSetColumnIndex(0);
            ImGui.Text(label);

            ImGui.TableSetColumnIndex(1);
            ImGui.SetNextItemWidth(-1);
            var value = getValue() ?? string.Empty;
            if (ImGui.InputText(id, ref value, 2048, flags))
            {
                UpdateConfig(() =>
                {
                    setValue(value);
                    plugin.ResetAutomaticWidgetUpdateTimer(false);
                });
            }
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

        private void DrawButtonSettings()
        {
            ImGui.TextWrapped("These are the settings affecting rich presence buttons. Buttons show up in your full profile and you can give people links to your website, social media, discord server or anything really in here. To enable a button it needs both text and a link! Keep the text short (31 characters at most) and make the link a full URL like https://example.com");
            if (!ImGui.BeginTable("bd_config_table", 4, ImGuiTableFlags.SizingStretchProp))
                return;

            ImGui.TableSetupColumn("Label", ImGuiTableColumnFlags.WidthFixed, 90f);
            ImGui.TableSetupColumn("Value1");
            ImGui.TableSetupColumn("Value2");
            ImGui.TableSetupColumn("Value3");

            // Button 1
            ImGui.TableNextRow();
            ImGui.TableSetColumnIndex(0);
            ImGui.Text("Button 1");

            ImGui.TableSetColumnIndex(1);
            var canEnable1 = configuration.IsPrimaryButtonConfigured();
            var isEnabled1 = canEnable1 && configuration.Enabled;
            if (!canEnable1)
                ImGui.BeginDisabled();

            if (ImGui.Checkbox("##bd_enabled1", ref isEnabled1))
                UpdateConfig(() => configuration.Enabled = isEnabled1);
            ImGui.SameLine(); ImGui.TextDisabled("Enabled");

            if (!canEnable1)
                ImGui.EndDisabled();

            ImGui.TableSetColumnIndex(2);
            var text1 = configuration.Text ?? string.Empty;
            if (ImGui.InputText("##bd_text1", ref text1, 512))
                UpdateConfig(() => configuration.Text = text1);
            ImGui.SameLine(); ImGui.TextDisabled("Text");

            ImGui.TableSetColumnIndex(3);
            var link1 = configuration.Link ?? string.Empty;
            if (ImGui.InputText("##bd_link1", ref link1, 512))
                UpdateConfig(() => configuration.Link = link1);
            ImGui.SameLine(); ImGui.TextDisabled("Link");

            // Button 2
            ImGui.TableNextRow();
            ImGui.TableSetColumnIndex(0);
            ImGui.Text("Button 2");

            ImGui.TableSetColumnIndex(1);
            var canEnable2 = configuration.IsSecondaryButtonConfigured();
            var isEnabled2 = canEnable2 && configuration.Enabled2;
            if (!canEnable2)
                ImGui.BeginDisabled();

            if (ImGui.Checkbox("##bd_enabled2", ref isEnabled2))
                UpdateConfig(() => configuration.Enabled2 = isEnabled2);
            ImGui.SameLine(); ImGui.TextDisabled("Enabled");

            if (!canEnable2)
                ImGui.EndDisabled();

            ImGui.TableSetColumnIndex(2);
            var text2 = configuration.Text2 ?? string.Empty;
            if (ImGui.InputText("##bd_text2", ref text2, 512))
                UpdateConfig(() => configuration.Text2 = text2);
            ImGui.SameLine(); ImGui.TextDisabled("Text");

            ImGui.TableSetColumnIndex(3);
            var link2 = configuration.Link2 ?? string.Empty;
            if (ImGui.InputText("##bd_link2", ref link2, 512))
                UpdateConfig(() => configuration.Link2 = link2);
            ImGui.SameLine(); ImGui.TextDisabled("Link");

            ImGui.EndTable();

            DrawButtonFeedback(1, configuration.Text, configuration.Link);
            DrawButtonFeedback(2, configuration.Text2, configuration.Link2);
        }

        // Says why a button will not show up in Discord, or what its link is sent as when https://
        // had to be added to it.
        private static void DrawButtonFeedback(int number, string? text, string? link)
        {
            var problem = PresenceButtonFactory.Validate(text, link, out var normalizedLink);
            switch (problem)
            {
                case PresenceButtonProblem.MissingLabel:
                case PresenceButtonProblem.MissingLink:
                    // An empty box is covered by the description above the table.
                    return;

                case PresenceButtonProblem.None:
                    if (string.Equals(normalizedLink, link?.Trim(), StringComparison.Ordinal))
                        return;

                    ImGui.PushStyleColor(ImGuiCol.Text, ButtonNoteColor);
                    ImGui.TextWrapped($"Button {number} will open {normalizedLink}");
                    ImGui.PopStyleColor();
                    return;

                default:
                    ImGui.PushStyleColor(ImGuiCol.Text, WarningColor);
                    ImGui.TextWrapped($"Button {number} is not shown: {PresenceButtonFactory.Describe(problem)}.");
                    ImGui.PopStyleColor();
                    return;
            }
        }

        private void DrawImageSettings()
        {
            ImGui.TextWrapped("These are the settings affecting rich presence image. Namely the big image next to your status text. You can set a default one that is in use in every zone, and then customize by setting zone specific images if you want. Like a pile of cash while in Gold Saucer ^^");
            ImGui.Text("Default Image URL");
            ImGui.SameLine();
            var imageUrl = configuration.ImageUrl ?? string.Empty;
            if (ImGui.InputText("##bd_image_url", ref imageUrl, 512))
                UpdateConfig(() => configuration.ImageUrl = imageUrl);

            ImGui.Separator();
            ImGui.Text("Zone Specific Settings");
            ImGui.Separator();
            ImGui.TextWrapped("Each zone can have its own image. A zone can also hide its location, which puts the text below in place of {Location}, or hide rich presence completely for as long as you are there. Handy for your house ^^");
            ImGui.Text("Hidden location text");
            ImGui.SameLine();
            var hiddenLocationText = configuration.HiddenLocationText ?? string.Empty;
            if (ImGui.InputText("##bd_hidden_location_text", ref hiddenLocationText, 128))
                UpdateZoneConfig(() => configuration.HiddenLocationText = hiddenLocationText);

            if (ImGui.Button("Add Zone"))
                UpdateConfig(() => configuration.ZoneImages.Add(new ZoneImage()));

            if (ImGui.BeginTable("bd_zone_images_table", 5, ImGuiTableFlags.SizingStretchProp))
            {
                // The two text columns share whatever width the fixed ones leave, so the table
                // fits the window instead of running past its edge.
                ImGui.TableSetupColumn("Enabled", ImGuiTableColumnFlags.WidthFixed, 80f);
                ImGui.TableSetupColumn("Area", ImGuiTableColumnFlags.WidthStretch);
                ImGui.TableSetupColumn("Image URL", ImGuiTableColumnFlags.WidthStretch);
                ImGui.TableSetupColumn("Visibility", ImGuiTableColumnFlags.WidthFixed, 130f);
                ImGui.TableSetupColumn("Delete", ImGuiTableColumnFlags.WidthFixed, 65f);


                for (var i = 0; i < configuration.ZoneImages.Count; i++)
                {
                    var zone = configuration.ZoneImages[i];
                    ImGui.TableNextRow();

                    ImGui.TableSetColumnIndex(0);
                    var zoneEnabled = zone.Enabled;
                    if (ImGui.Checkbox($"##zone_enabled_{i}", ref zoneEnabled))
                        UpdateZoneConfig(() => configuration.ZoneImages[i].Enabled = zoneEnabled);
                    ImGui.SameLine(); ImGui.TextDisabled("Enabled");

                    ImGui.TableSetColumnIndex(1);
                    var area = zone.Area ?? string.Empty;
                    if (ImGui.InputText($"##zone_area_{i}", ref area, 100))
                        UpdateZoneConfig(() => configuration.ZoneImages[i].Area = area);
                    ImGui.SameLine(); ImGui.TextDisabled("Zone");

                    ImGui.TableSetColumnIndex(2);
                    var url = zone.ImageUrl ?? string.Empty;
                    if (ImGui.InputText($"##zone_url_{i}", ref url, 100))
                        UpdateZoneConfig(() => configuration.ZoneImages[i].ImageUrl = url);
                    ImGui.SameLine(); ImGui.TextDisabled("Image URL");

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
        }

        private static string DescribeZoneVisibility(ZoneVisibility visibility)
            => visibility switch
            {
                ZoneVisibility.HideLocation => "Hide location",
                ZoneVisibility.HidePresence => "Hide presence",
                _ => "Show",
            };

        private void DrawGeneralSettings()
        {
            ImGui.TextWrapped("These are the general settings affecting rich presence only");
            DrawPresenceToggle();

            if (ImGui.CollapsingHeader("Characters", ImGuiTreeNodeFlags.DefaultOpen))
                DrawCharacterSettings();

            if (ImGui.CollapsingHeader("Status text", ImGuiTreeNodeFlags.DefaultOpen))
                DrawStatusTextSettings();

            if (ImGui.CollapsingHeader("Buttons", ImGuiTreeNodeFlags.DefaultOpen))
                DrawButtonSettings();

            if (ImGui.CollapsingHeader("Images and Zones", ImGuiTreeNodeFlags.DefaultOpen))
                DrawImageSettings();
        }

        private void DrawPresenceToggle()
        {
            var presenceEnabled = configuration.PresenceEnabled;
            if (ImGui.Checkbox("Show rich presence", ref presenceEnabled))
                plugin.SetPresenceEnabled(presenceEnabled);
            ImGui.SameLine(); ImGui.TextDisabled("Also /drp on, /drp off and /drp toggle");

            if (configuration.PresenceEnabled)
                return;

            ImGui.PushStyleColor(ImGuiCol.Text, WarningColor);
            ImGui.TextWrapped("Rich presence is paused. Discord shows nothing from it until you turn it back on.");
            ImGui.PopStyleColor();
        }

        private void DrawCharacterSettings()
        {
            configuration.Characters ??= new();

            ImGui.TextWrapped("Pick which of your characters Discord gets to hear about. A hidden character sends nothing at all, no rich presence and no widget updates. Handy for alts ^^");

            DrawCurrentCharacterVisibility();

            var hideUnlisted = configuration.HideUnlistedCharacters;
            if (ImGui.Checkbox("Hide every character that is not on the list", ref hideUnlisted))
                UpdateCharacterConfig(() => configuration.HideUnlistedCharacters = hideUnlisted);
            ImGui.TextDisabled("With this on only the characters listed as shown are visible, so a new alt starts out hidden.");

            if (configuration.Characters.Count == 0)
                return;

            if (!ImGui.BeginTable("bd_characters_table", 4, ImGuiTableFlags.SizingStretchProp))
                return;

            ImGui.TableSetupColumn("Character", ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableSetupColumn("World", ImGuiTableColumnFlags.WidthStretch);
            ImGui.TableSetupColumn("Visibility", ImGuiTableColumnFlags.WidthFixed, 130f);
            ImGui.TableSetupColumn("Delete", ImGuiTableColumnFlags.WidthFixed, 65f);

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
                ImGui.TextDisabled("Log in to a character to show or hide it here.");
                return;
            }

            var character = current.Value;
            var hidden = configuration.IsCharacterHidden(character.Name, character.HomeWorldId);
            var worldName = plugin.GetWorldName(character.HomeWorldId);

            ImGui.AlignTextToFramePadding();
            if (hidden)
            {
                ImGui.PushStyleColor(ImGuiCol.Text, WarningColor);
                ImGui.Text($"Playing {character.Name} ({worldName}), who is hidden.");
                ImGui.PopStyleColor();
            }
            else
            {
                ImGui.Text($"Playing {character.Name} ({worldName}), who is shown.");
            }

            ImGui.SameLine();
            if (ImGui.Button(hidden ? "Show this character" : "Hide this character"))
                plugin.SetCharacterHidden(character, !hidden);
        }

        private static string DescribeCharacterVisibility(bool hidden)
            => hidden ? "Hidden" : "Shown";

        private void DrawStatusTextSettings()
        {
            ImGui.TextWrapped("Status text is the text displayed prominently in rich presence. " +
                              "You can control how much or little you want to share in it. " +
                              "Just edit the contents of the text boxes below as you see fit");
            ImGui.TextDisabled("Placeholders: {CharacterName}, {PartySize}, {Location}");

            if (!ImGui.BeginTable("bd_status_text_table", 2, ImGuiTableFlags.SizingStretchProp))
                return;

            ImGui.TableSetupColumn("Line", ImGuiTableColumnFlags.WidthFixed, 100f);
            ImGui.TableSetupColumn("Text");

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

        private void DrawDebugSettings()
        {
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

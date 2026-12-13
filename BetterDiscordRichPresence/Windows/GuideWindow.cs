using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Windowing;
using Dalamud.Utility;

namespace BetterDiscordRichPresence.Windows
{
    internal sealed class GuideWindow : Window, IDisposable
    {
        private const string DeveloperPortalUrl = "https://discord.com/developers/applications";
        private const string InstallerScriptUrl =
            "https://gist.githubusercontent.com/RayaSerahill/115b56f8551f5f64bbc748d7437de06f/raw/32ed2629eba718470cc5424b4a177b3250e7b4ef/FFXIV_Widget_Creator.js";
        private const string DiscordInviteUrl = "https://discord.gg/aSHVCS97HV";

        public GuideWindow()
            : base("Guide###BDRP_Guide")
        {
            Size = new Vector2(560, 420);
            SizeCondition = ImGuiCond.FirstUseEver;
        }

        public void Open() => IsOpen = true;

        public void Dispose() { }

        public override void Draw()
        {
            ImGui.PushStyleColor(ImGuiCol.Text, new Vector4(1f, 0.25f, 0.18f, 1f));
            ImGui.TextWrapped(
                "This uses experimental Discord endpoints and can break at any time. Step 6 runs a script " +
                "of mine in your browser, so have someone who reads code, or an AI, check it first. " +
                "Keep your bot token private.");
            ImGui.PopStyleColor();

            ImGui.Spacing();
            ImGui.Separator();

            DrawStep("1. Fill in every field on the Widget tab. Temporary values are fine.");

            DrawStep(
                "2. Create a new application in the Discord Developer Portal. If it asks why you are there, " +
                "any answer works.");
            if (ImGui.Button("Copy developer portal URL"))
                ImGui.SetClipboardText(DeveloperPortalUrl);

            DrawStep("3. The application's name and icon show at the top of the widget, so choose them for that.");

            DrawStep(
                "4. Under Games -> Social SDK, fill in the form. Use an email you check, the rest can be made up.");

            DrawStep("5. With the application still open, press F12 and go to the Console tab.");

            DrawStep(
                "6. Open the script URL, copy the script, paste it into the console and press Enter. " +
                "It uploads the widget asset, creates the widget config, publishes the layout, authorizes " +
                "Social Layer Presence and adds the widget to your profile. Only run it on an application you own.");
            if (ImGui.Button("Copy script URL"))
                ImGui.SetClipboardText(InstallerScriptUrl);

            DrawStep("7. Wait for the console to say it is done. If it fails, read the error before trying again.");

            DrawStep(
                "8. Fill in the Bot section of the Widget tab. Application ID is under General Information, " +
                "the bot token under Bot, and your user ID comes from right clicking your avatar with " +
                "developer mode on.");

            DrawStep("9. Press Update widget. Restart Discord if the widget does not show up.");

            ImGui.Spacing();
            ImGui.Separator();
            DrawStep("Stuck? Ask in the puni.sh Discord or in mine.");
            if (ImGui.Button("Discord invite"))
                Util.OpenLink(DiscordInviteUrl);
        }

        private static void DrawStep(string text)
        {
            ImGui.Spacing();
            ImGui.TextWrapped(text);
        }
    }
}

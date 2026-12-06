using System;
using System.Diagnostics.CodeAnalysis;
using System.Text;
using DiscordRPC;

namespace BetterDiscordRichPresence.Services
{
    internal enum PresenceButtonProblem
    {
        None,
        MissingLabel,
        MissingLink,
        LabelTooLong,
        LinkTooLong,
        InvalidLink,
    }

    // DiscordRPC validates buttons inside its property setters and throws when it does not like
    // what it gets: the label may be at most 31 bytes and the link has to be an absolute URI of at
    // most 512 bytes. Both values are typed in by the user, so they go through here before they
    // get anywhere near a Button.
    internal static class PresenceButtonFactory
    {
        public const int MaxLabelBytes = 31;
        public const int MaxLinkBytes = 512;

        private const string DefaultScheme = "https://";

        // Checks a label/link pair the same way DiscordRPC will. On success normalizedLink is the
        // link that would be sent, which gains https:// when the user left the scheme out.
        public static PresenceButtonProblem Validate(string? label, string? link, out string normalizedLink)
        {
            normalizedLink = string.Empty;

            var trimmedLabel = label?.Trim() ?? string.Empty;
            var trimmedLink = link?.Trim() ?? string.Empty;

            if (trimmedLabel.Length == 0)
                return PresenceButtonProblem.MissingLabel;

            if (trimmedLink.Length == 0)
                return PresenceButtonProblem.MissingLink;

            if (Encoding.UTF8.GetByteCount(trimmedLabel) > MaxLabelBytes)
                return PresenceButtonProblem.LabelTooLong;

            if (!TryNormalizeLink(trimmedLink, out var candidate))
                return PresenceButtonProblem.InvalidLink;

            if (Encoding.UTF8.GetByteCount(candidate) > MaxLinkBytes)
                return PresenceButtonProblem.LinkTooLong;

            normalizedLink = candidate;
            return PresenceButtonProblem.None;
        }

        public static bool TryCreate(
            string? label,
            string? link,
            [NotNullWhen(true)] out Button? button,
            out PresenceButtonProblem problem)
        {
            button = null;
            problem = Validate(label, link, out var normalizedLink);
            if (problem != PresenceButtonProblem.None)
                return false;

            try
            {
                button = new Button { Label = label!.Trim(), Url = normalizedLink };
                return true;
            }
            catch (Exception)
            {
                // Validate mirrors the library's rules, but if the two ever disagree a missing
                // button is a much better outcome than an exception in the draw loop.
                button = null;
                problem = PresenceButtonProblem.InvalidLink;
                return false;
            }
        }

        public static string Describe(PresenceButtonProblem problem)
            => problem switch
            {
                PresenceButtonProblem.None => string.Empty,
                PresenceButtonProblem.MissingLabel => "it needs some text",
                PresenceButtonProblem.MissingLink => "it needs a link",
                PresenceButtonProblem.LabelTooLong => $"the text is too long, Discord allows at most {MaxLabelBytes} bytes",
                PresenceButtonProblem.LinkTooLong => $"the link is too long, Discord allows at most {MaxLinkBytes} bytes",
                _ => "the link is not a valid URL, it should look like https://example.com",
            };

        private static bool TryNormalizeLink(string link, out string normalized)
        {
            if (IsAbsoluteUri(link))
            {
                normalized = link;
                return true;
            }

            // "discord.gg/abc" and "www.example.com" are what people actually paste. Those are not
            // absolute URIs, but they are once they have a scheme in front of them.
            if (LooksSchemeless(link) && IsAbsoluteUri(DefaultScheme + link))
            {
                normalized = DefaultScheme + link;
                return true;
            }

            normalized = string.Empty;
            return false;
        }

        // Same check DiscordRPC runs in Button.Url.
        private static bool IsAbsoluteUri(string value)
            => Uri.TryCreate(value, UriKind.Absolute, out _);

        // A scheme can only sit before the first '/', '?' or '#'. A colon after that (a port or a
        // query value) does not count, and neither does a half typed "https:/".
        private static bool LooksSchemeless(string link)
        {
            var colon = link.IndexOf(':');
            if (colon < 0)
                return true;

            var delimiter = link.IndexOfAny(['/', '?', '#']);
            return delimiter >= 0 && delimiter < colon;
        }
    }
}

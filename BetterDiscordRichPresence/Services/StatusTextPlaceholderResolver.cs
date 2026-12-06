using System;
using System.Collections.Generic;

namespace BetterDiscordRichPresence.Services
{
    internal sealed class StatusTextPlaceholderResolver
    {
        private readonly IReadOnlyList<StatusTextPlaceholderDefinition> placeholders =
            new[]
            {
                new StatusTextPlaceholderDefinition("{CharacterName}", context => context.CharacterName),
                new StatusTextPlaceholderDefinition("{PartySize}", context => context.PartySize),
                new StatusTextPlaceholderDefinition("{Location}", context => context.Location),
            };

        public string Resolve(string template, StatusTextPlaceholderContext context)
        {
            foreach (var placeholder in placeholders)
            {
                template = template.Replace(
                    placeholder.Token,
                    placeholder.GetValue(context),
                    StringComparison.Ordinal);
            }

            return template;
        }
    }

    internal readonly record struct StatusTextPlaceholderDefinition(
        string Token,
        Func<StatusTextPlaceholderContext, string> GetValue);

    internal readonly record struct StatusTextPlaceholderContext(
        string CharacterName,
        string PartySize,
        string Location);
}

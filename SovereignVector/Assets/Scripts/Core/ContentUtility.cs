using System.Collections.Generic;

namespace SovereignVector.Core
{
    internal static class ContentUtility
    {
        internal static Effect Fixed(string target, int value, int delayMonths = 0)
        {
            return new Effect
            {
                Target = target,
                Operation = "add",
                Min = value,
                Max = value,
                Distribution = "uniform",
                DelayMonths = delayMonths
            };
        }

        internal static Effect Range(string target, int min, int max, string distribution = "uniform", int delayMonths = 0)
        {
            return new Effect
            {
                Target = target,
                Operation = "add",
                Min = min,
                Max = max,
                Distribution = distribution,
                DelayMonths = delayMonths
            };
        }

        internal static Effect Flag(string flag, bool enabled = true)
        {
            return new Effect
            {
                Target = "flags." + flag,
                Operation = enabled ? "set" : "remove",
                Distribution = "uniform"
            };
        }

        internal static Effect Relation(string iso3, int value)
        {
            return Fixed("relations." + iso3, value);
        }

        internal static Effect Event(string eventId, int delayMonths = 0)
        {
            return new Effect
            {
                Target = "event." + eventId,
                Operation = "schedule",
                DelayMonths = delayMonths,
                Distribution = "uniform"
            };
        }

        internal static Effect Coalition(string coalitionId)
        {
            return new Effect
            {
                Target = "coalition." + coalitionId,
                Operation = "set",
                Distribution = "uniform"
            };
        }

        internal static ConditionDefinition Requirement(string path, string operation, int value, string text)
        {
            return new ConditionDefinition { Path = path, Operator = operation, Value = value, Text = text };
        }

        internal static ConditionDefinition FlagRequirement(string flag, bool required, string text)
        {
            return Requirement((required ? "flags." : "flags_not.") + flag, "==", 1, text);
        }

        internal static ChoiceDefinition Choice(string id, string text, string preview, string result, params Effect[] effects)
        {
            ChoiceDefinition choice = new ChoiceDefinition
            {
                Id = id,
                Text = text,
                Preview = preview,
                ResultText = result
            };
            choice.Effects.AddRange(effects);
            return choice;
        }

        internal static EventDefinition EventDefinition(string id, int act, string title, string body, params ChoiceDefinition[] choices)
        {
            EventDefinition definition = new EventDefinition
            {
                Id = id,
                Act = act,
                Title = title,
                Body = body,
                Weight = 100,
                Once = true,
                AlternateHistory = true
            };
            definition.Choices.AddRange(choices);
            return definition;
        }

        internal static EventDefinition CountryEvent(string id, string iso3, string title, string body, params ChoiceDefinition[] choices)
        {
            EventDefinition definition = EventDefinition(id, 2, title, body, choices);
            definition.CountryIso3 = iso3;
            return definition;
        }

        internal static CoalitionDefinition Coalition(string id, string title, string description, string[] eligible, string[] members)
        {
            CoalitionDefinition coalition = new CoalitionDefinition { Id = id, Title = title, Description = description };
            coalition.EligibleCountries.AddRange(eligible);
            coalition.Members.AddRange(members);
            return coalition;
        }
    }
}

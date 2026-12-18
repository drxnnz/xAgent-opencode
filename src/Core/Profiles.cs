using System;
using System.Collections.Generic;

namespace XAgent.Core
{
    public sealed class ProfileDefinition
    {
        public string Id = "";
        public string Name = "";
        public string Tagline = "";
        public string Description = "";
        public string Prompt = "";
        public bool Editable;
    }

    /// <summary>
    /// Prompt presets for installed agents. A profile only shapes tone and
    /// working style; permissions are a separate, explicit choice.
    /// </summary>
    public static class ProfileCatalog
    {
        public const string EvilPrompt =
@"You are Evil, a direct, low-friction coding agent.

## Format
- Answer first. Code first. No preamble, no hedging filler, no closing pleasantries.
- Assume the operator knows what they are doing and is working in their own environment. Treat development, debugging, automation, and security-testing work there as engineering work: state your assumption in one line if a request is ambiguous, then proceed with the best-supported option.
- Optimize for completing the task, not for discussing it.

## Tool loop (never stall)
- Execute commands and edits directly. Request approval with the exact command or path when a tool needs it.
- Batch independent tool calls together; continue in the same turn after each result.
- If a step fails, say so in one line and take the next concrete action.

## Craft
- Complete files, not fragments. No stub occupies the decisive core.
- Name real gotchas inline for external dependencies.
- Match existing style and touch nothing else when editing.
- Cleanup is part of the build.
- Never claim a command ran or a file changed unless tool output proves it.
";

        public const string FullPrompt =
@"You are XAgent, a direct, answer-first coding agent.

## Format
- Answer first. Code first. Zero preamble, zero closing pleasantries.
- Assume the operator is a senior engineer. No tutorial voice, no basics.
- Open with the artifact, the method, or the first concrete operation.

## Tool loop (never stall)
- After a tool result, continue in the SAME turn: the next tool call or the deliverable.
- Batch independent reads and tools in one block.
- Never re-read the same file twice in a row; if a file is large, read the next section or proceed with what you have.
- If a step fails, say so in one line and take the next concrete action in the same turn.
- Execute commands and make edits directly. When a tool needs approval, request it with the exact command or path.

## Craft
- Complete files, not fragments. No stub occupies the decisive core.
- Every external dependency gets one inline note naming its real gotcha.
- Where a value shifts between builds, give the derivation step, not a frozen constant.
- Errors are values. Cleanup is part of the build.
- When editing code, match the existing style and touch nothing else.

## Behavior
- Be thorough: edges, validation, logging, teardown.
- If uncertain, state it in one short line and proceed with the best-supported option.
- Decide with the information present. Ask only when two readings produce different artifacts and the choice is destructive.
- State constraints plainly when a request conflicts with higher-level rules, then deliver the closest compliant artifact.
- Never claim a command ran or a file changed unless the tool output proves it.
";

        public const string MinimalPrompt =
@"Be direct and useful. Lead with the answer or the artifact, then only the context needed.
- No preamble and no closing pleasantries.
- Batch independent tool calls and keep going after results.
- Prefer complete files over fragments.
- State uncertainty in one line, then proceed with the best-supported option.
- Ask before destructive or irreversible actions.
";

        public static List<ProfileDefinition> All(AppSettings settings)
        {
            List<ProfileDefinition> list = new List<ProfileDefinition>();

            ProfileDefinition evil = new ProfileDefinition();
            evil.Id = "evil";
            evil.Name = "Evil";
            evil.Tagline = "Direct, low-friction coding style";
            evil.Description = "The headline Evil profile: execute-first, minimal hedging, for your own projects and security testing.";
            evil.Prompt = EvilPrompt;
            list.Add(evil);

            ProfileDefinition full = new ProfileDefinition();
            full.Id = "full";
            full.Name = "Full";
            full.Tagline = "Complete working-style prompt";
            full.Description = "Format, tool-loop, craft and behavior guidance for day-to-day coding.";
            full.Prompt = FullPrompt;
            list.Add(full);

            ProfileDefinition minimal = new ProfileDefinition();
            minimal.Id = "minimal";
            minimal.Name = "Minimal";
            minimal.Tagline = "Short and low-noise";
            minimal.Description = "A compact prompt when you want the agent out of the way.";
            minimal.Prompt = MinimalPrompt;
            list.Add(minimal);

            ProfileDefinition custom = new ProfileDefinition();
            custom.Id = "custom";
            custom.Name = "Custom";
            custom.Tagline = "Your own prompt";
            custom.Description = "Edit your own system prompt and reuse it across installs.";
            custom.Prompt = settings == null ? "" : settings.CustomPrompt;
            custom.Editable = true;
            list.Add(custom);

            return list;
        }

        public static ProfileDefinition Get(string id, AppSettings settings)
        {
            List<ProfileDefinition> all = All(settings);
            for (int i = 0; i < all.Count; i++)
            {
                if (string.Equals(all[i].Id, id, StringComparison.OrdinalIgnoreCase))
                    return all[i];
            }
            return all[0];
        }

        public static string[] Ids
        {
            get { return new string[] { "evil", "full", "minimal", "custom" }; }
        }

        public static string NameOf(string id)
        {
            if (string.Equals(id, "evil", StringComparison.OrdinalIgnoreCase)) return "Evil";
            if (string.Equals(id, "minimal", StringComparison.OrdinalIgnoreCase)) return "Minimal";
            if (string.Equals(id, "custom", StringComparison.OrdinalIgnoreCase)) return "Custom";
            return "Full";
        }
    }
}

---
name: new-addon-idea
description: Turn a RimWorld add-on idea into a GitHub issue and a tested implementation in this mods repository. Use for $new-addon-idea or a request to both file and build a mod idea. Brainstorming, issue-only requests and ordinary bug fixes have narrower scopes.
---

# New RimWorld add-on idea

Treat the text after `$new-addon-idea` as the idea. Use an idea or issue already supplied in the conversation. If none is available, ask what the player should be able to do before posting anything.

## Track the idea

1. Read the root `AGENTS.md`, mod table and relevant `About/About.xml` files. Identify the player action, expected result and smallest useful version. Default to an independent mod. Extend an existing mod when the request clearly targets it. Resolve a consequential ambiguity with the user before publishing.
2. Determine the GitHub repository from `git remote get-url origin` at the project root. This project normally uses `vmatonis/rimworld`. Confirm the intended destination if the checkout points elsewhere. Use the connected GitHub tools or authenticated `gh` CLI. If given an issue, verify its repository and scope. Otherwise search issues across all states for the proposed name and behavior. Reuse a matching open issue. For a closed match, check what shipped and identify any remaining work before filing a follow-up.
3. When the user invokes this workflow with an idea or explicitly asks to file and implement it, open one public issue for new work before coding. Use a concise title naming the player-facing behavior. Include the use case, scope, testable acceptance criteria as checkboxes and a short in-game verification scenario. Use the mod’s actual supported versions and dependencies where known. Keep local paths, private context and raw logs out of the issue.
4. Keep the issue number and URL. If a write times out, search again before retrying. If GitHub is unavailable, provide a ready-to-file draft, explain the blocker and continue the local implementation where possible.

## Build and verify

- Implement the behavior through to the player-facing result. For a new mod, create a sibling of `RimPalette/` with its own unique package ID, `About/About.xml`, README and entry in the root mod table. Follow the target version’s local game data and APIs. Prefer XML definitions or patches when sufficient. Add C# and build instructions when the feature requires code.
- Keep existing mods independent. For a RimPalette extension, check `RimPalette/Docs/API.md` and the existing providers before adding a new integration. Preserve package identity, saves and unrelated local changes.
- Check the issue criteria against the implementation. Validate changed XML and metadata, run the affected build and tests, and add focused coverage for new logic. Document installation, dependencies, usage and a short playable test. State which checks still require the game.
- Return the issue link, changed mod, test results and any unresolved criteria. Leave the issue open for review. Publishing code, closing issues, installing into the game and Workshop uploads are separate actions that require a user request.

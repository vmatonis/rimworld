# Do It Now

Select a wall blueprint and click **Do it now**. The most skilled eligible builder gets an immediate order, even if they're doing ordinary work elsewhere. When builders have equal skill, the closest wins. The wall stays urgent through deliveries, interruptions and construction.

## Install

Requires RimWorld 1.7 and Core. No DLC, Harmony or other mods are required.

1. Extract `DoItNow-0.1.0.zip` into the game's `Mods` folder. Check for `Mods/DoItNow/About/About.xml` and `Mods/DoItNow/Assemblies/DoItNow.dll`.
2. Enable **Do It Now** after Core and restart RimWorld. Existing colonies can use it.
3. Select a supported task on the map. The fast-forward button appears among its normal selection commands. Hover for the task it will prioritize.

## What the button does

Click **Do it now** for an immediate assignment attempt. If the game is paused, the colonist starts moving when you unpause. A message names the assigned colonist or tells you the task is waiting. Hover over **Cancel priority** to check who has the job.

If nobody can work on it, the mod retries every 60 game ticks, about once a second at normal speed. Requests belong to their map and survive saving and loading. The mod checks again after each job or interruption. A different colonist can take over. It keeps the Work tab and existing player orders intact.

Click **Cancel priority** on the target to withdraw the request and interrupt the mod's own job if possible. The original plan, designation or bill remains, so a colonist may still pick it through normal scheduling. Clearing only the colonist's order leaves the target urgent.

## Supported work

| Select | What gets priority |
| --- | --- |
| A player blueprint or construction frame, including floors | Delivery and construction. Haulers can deliver supplies. A builder finishes the frame. |
| A broken or damaged player building | Component replacement or repair under normal repair rules |
| A worktable | Its first active finite production bill, including bills added by Build Bills. The request ends when satisfied, suspended or deleted. A leading *Do forever* bill has no finish, so it gets no button. |
| A loose item eligible for hauling | Transport to better storage |
| A player building marked for flicking, uninstalling or deconstruction | The existing order |
| A rock marked for mining or a plant marked for cutting or harvesting | The existing designation |
| Filth in the home area | Cleaning |

Existing building orders take precedence over repair and production. The button never creates a destructive designation or changes the bill list order. Jobs without a relevant skill use distance. Distance is measured in a straight line among reachable candidates.

The mod only assigns free colonists with the work enabled. Drafted, sleeping, downed or mentally unavailable colonists, workers carrying things and those with player orders or emergency work are skipped. The task may wait for supplies, a reservation, an allowed route, a qualified worker or a working bench. It does not make materials or bypass locked areas. To remove the mod, cancel pending priorities and save a copy before disabling it.

## Build and test

Install the .NET 10 SDK and RimWorld 1.7. From the repository root, run the following command.

```sh
dotnet run --project DoItNow/Tests -c Release
```

This builds and checks `DoItNow/dist/DoItNow-0.1.0.zip` without deploying. To build only, run `dotnet build DoItNow/Source -c Release`. If Steam discovery fails, set `RIMWORLD_MANAGED` to the directory containing `Assembly-CSharp.dll` and `UnityStubs.dll`. On macOS this is inside `RimWorld.app/Contents/MacOS`.

## Colony playtest

1. Pause with two awake, undrafted builders. Give the closer one lower Construction skill. Plan two walls with available materials. Click **Do it now** on the farther wall and verify that the better builder gets the order and delivers there first. Repeat with equal skills to check distance.
2. Interrupt the worker by drafting them. Verify another eligible worker takes over when the reservation clears. Save and reload while the wall is still a frame. Expect one priority, which clears on completion.
3. Try a blueprint with missing resources. Check the waiting message. Cancel priority and verify the plan remains. Try again, provide the supplies and let the job finish.
4. Prioritize a two-cut stonecutting bill. Verify the best eligible crafter starts work. Cancel the priority and check that the bill, its position, the Work tab and unrelated player orders are unchanged.
5. Check a mining designation, a damaged building and a haulable stack. Remove a designation while waiting. Verify the button clears and no replacement task is created.

Track playtest results in [issue #2](https://github.com/vmatonis/rimworld/issues/2).

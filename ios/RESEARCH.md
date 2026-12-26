# Advances

The page shows all 67 advances and how they depend on each other. It finds the quickest way to one or more of them, and saves the goals as plans.
It opens from the start screen, or with *Plan* during a turn.

## The map

One finger moves it, two fingers zoom, and a tap shows what an advance needs, what it leads to, what it gives and what it ends.

| Look | Meaning |
|---|---|
| Green, ✓ | Known |
| Orange | In research |
| Blue, number | A step on the way to the goals |
| ★ | A goal |
| Light border | Can be researched next |

## Plans

- Goals can be chosen on the map or by what they give: an advance, unit, building, wonder or government. The order decides what comes first
- The way starts at a new game, at a saved game, or at the current state of the running game. *What if I had it?* tries an advance, for example one that could be traded
- A plan only contains the goals, in `Plans.json` in the documents of the app. So it fits every game, and the way is always calculated again
- *Follow in this game*: when the game asks for the next advance, the button with the star chooses the next step. Nothing is chosen automatically. In multiplayer games each player follows an own plan, a game with one player is recognized by the name of the leader and the civilization

## Rules

They are the ones of the game, `ResearchPlanner` only calculates with them and changes nothing.

- An advance costs `count * max(difficulty * 2 + 6, 11 - count)`, where `count` grows with each one, and twice as much from 1 AD. It doesn't matter which advance it is, so the quickest way is the one with the fewest advances
- Above Chieftain the game leaves some of the possible advances out of its list, depending on `count`. The planner knows the list. If none of the needed ones is offered, it adds the smallest number of others and says so
- The turns are an estimate with the science of the last turn. Advances from trades, huts, conquest, the Great Library and Darwin's Voyage aren't predicted

## Code

`src/Game/Research` has the rules, the way and the plans, `ios/Research` the page. The tests compare the list of the planner with the menu of the game, and play a game that follows a plan.

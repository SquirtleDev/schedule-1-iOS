# Progress

Nightshift Market is on `codex/nightshift-rebuild`. The previous coastal game remains recoverable at `12fb298` and on its own branch.

## Implemented

- Fictional Glimmer and Moon Fizz production, packing, tuning, wear, inventory, storage transfers, an item catalogue, and a quick-select hotbar.
- Customer offers, counteroffers, appointments, repeat sales, relationship effects, conversation histories, account transfers, income and expenses, and difficulty-based heat.
- First-person play, a landscape phone interface, property floor plans, leased interiors with visible furnishings, a cargo van with storage and parking, and a park, fuel stop, and patrol desk.
- Staff assignment, wages, automated processing using shared storage, in-game clock, lighting changes, save recovery, mobile controls, and controller mappings.

## Verified build

Commit `61f0658` passed 10 simulation tests and two iPhone simulator tests. The build run produced the unsigned ARM64 IPA, test results, and five captures. [GitHub Actions run](https://github.com/dracomain64n63-maker/schedule-1-iOS/actions/runs/48560701561)

## Continuation

The priority after simulator validation is a signed installed run with touch, audio, controller, van driving, and resume tests on an iPhone 13 or 14. Gather frame timing and memory in Instruments before expanding the district without a device performance baseline. See KNOWN_ISSUES.md for remaining scope. Keep business rules in RelayCore and add regression coverage before expanding them.

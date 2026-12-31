# Internals

Notes for developers. Players do not need them.

## The ship exit

One component (`ShipExit`) finds the real exit opening of the ship in use, once per ship, and every slime job reads only it: the ramp and deck checks, the aboard switch at the door, the door keep-out, launches at landing, the door shot, the too-big home point, the chain release, flying home, Distraction, and the Porter and Scavenger returns. The outward direction is always a hull axis (ship-local +-x or +-z): the room-box face the game's outside door point lies beyond. It is never taken from the ship origin or the door object. From that point, `DoorPointExit` marches inward until solid hull stands on both sides, which gives the threshold and width. The finder then gathers the other candidates (the door object, the door panels, the walk-map crossing, the inner room box face), each with its normal snapped to a hull axis (a raw normal more than 15 degrees off an axis is rejected) and also slid along the wall to the real gap, and accepts one only if it is a real opening: not inside a wall, clear from inside to outside, solid jambs on both sides, a width of 1 to 3.5 m, and a normal within 15 degrees of a hull axis. A passing door-point candidate wins. If none passes, the outside door point with the snapped axis and a 1.6 m width is used and a warning is logged; the door object is never used. The load log has one `Ship exit candidate` line per candidate (pass, or the rule it broke) and one `Ship exit chosen` line. It works on the standard ship and the two-story ship, with no fixed positions.


## Wander and job log lines

With `DebugLogging` on, a slime that goes around or waits for a monster logs these lines:

- `Slime goes around (<monster>, <kind>): <d> m, detour +<x> m`
- `Slime waits (Monster, <kind>): <monster> <d> m, retry <n> of <max>`
- `Slime retries (<kind>): route clear`
- `Slime gives up (<kind>): <reason>`
- `Slime ignores`, `Slime flees`, `Slime resumes`
- `Slime keeps clear (<monster>, <kind>): <d> m, detour +<x> m`
- `Slime flees (<monster>, <kind>): hit`

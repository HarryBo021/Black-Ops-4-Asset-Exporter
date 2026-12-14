Blak's T8-T7 Conversion Rig
---

CREDITS:
DTZxPorter
Collie
Azsry
Scobalula

---

Installation: Extract contents of this zip somewhere.

---

Notes:
- Although it may not be widespread known, you do not have to add the _t7 suffix to import animations any more. In one of SE Tools' updates, Porter gave the priority for non-namespaced joints to be animated over namespaced ones.

- DO NOT release a weapon or share content of a weapon that has been ported from Black Ops IIII until after the release of the full game. Activision are known to give out C&D or DMCA orders to people who try to do these actions before launch.

- Exporting animations;
General: t7:tag_torso + t7:tag_cambone, select hierarchy
ADS: t7:tag_view + t7:tag_torso, DO NOT select hierarchy

- If you want to have a shelf move the gun to its skeletal position, this can still be done, but beware that the gun will be renamed to j_gun, and to prevent error you need to rename it back to tag_weapon.

- If animations appear stretched and the gun is not in the hands, and you *know* it's a viewmodel animation, you have not patched the animation with Scobalula's SEAnimPatcher. It can be found on Modme or on his repo; https://github.com/Scobalula/SEAnimPatcher

- And finally, this is a pretty early rig, and I can't guarantee that there won't be problems. The rig is simple as 3arc appears to have kept t7 in mind when making the t8 rig, so results should be 1:1, but if you encounter an issue please let me know.

---
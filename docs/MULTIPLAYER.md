# Multiplayer

Part of the [player guide](https://github.com/bernvaughn/lethal-company-good-for-business/blob/main/docs/GUIDE.md).

- Every player needs the mod. It adds network prefabs, so a player without it cannot join.
- Every player must use the same config file as the host. The host's values decide gameplay. Copy the host's `com.bernvaughn.GoodForBusiness.cfg` to every player. A few client-side visuals read the player's own config: the scan node size text, the Medic shrink scale, the Medic bite check, the searchlight pick, the squeeze pose and the orbit tumble speed. They differ only if the configs differ.
- `StorePrice` and `SoldInStore` must match on all players. If the store lists differ, a client's purchase can deliver the wrong item.
- `EnableMod` must match on all players. With it off, the mod does nothing and adds no network prefabs.
- A bounce is decided on the falling player's own game. The squash and the boing are sent through the host and shown to everyone.
- First-time tips (`ShowFirstTimeTips`) are decided on each player's own game. The host keeps its record in the save. A client keeps its own record for each host.
- `NeverEatNames` and `AllowSlimedBeehive` are also read on the client. A different value gives wrong tips or a refused feed.


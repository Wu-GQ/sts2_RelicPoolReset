# Changelog

The first public source release is **2.0.0**. Version numbers follow the in-game
mod manifest (`mod_manifest.json`).

---

## 2.0.0

### English

When a relic queue cannot satisfy a pull, the mod refills it from the run's
pool in a fixed, seed-derived order instead of giving a Circlet.

- Personal reward and shop queues loop this way.
- The shared treasure-chest bag loops the same way. Vanilla only auto-refills
  that bag in multiplayer; in singleplayer an empty chest would otherwise
  produce Circlets, so 2.0.0 fills that gap too.
- If the requested rarity has no unowned relic left, the pull is filled from
  another rarity that does, in a fixed order. A Circlet is left in place only
  when every personal rarity is exhausted for that player (or, for the chest,
  when nobody in the run has an unowned relic left in those rarities).
- Relic Reward Choice pulls several relics before you pick. Relics already on
  that screen are not put back into the bag mid-choice, so one choice cannot
  show the same relic twice.
- The loop order is recomputed from the run seed, the model database, and
  current relic ownership. There is no sidecar save file and no extra network
  traffic.
- No settings, and no dependency on BaseLib or RitsuLib.
- Verified on Slay the Spire 2 `0.114.0`. The in-game minimum remains `0.113.1`.

This replaces an unpublished snapshot-and-sidecar design.

### 简体中文

当一次遗物抽取无法满足时，模组按固定的、由种子导出的顺序从本局遗物池补货，
而不是发头环。

- 个人奖励队列和商店队列按此循环。
- 共用宝箱袋子同样循环。原版只在多人里会自动给共用袋子补货；单人里袋子抽空
  就会发头环，2.0.0 把这个缺口也补上。
- 若请求的稀有度已没有未拥有的遗物，则按固定顺序从其它仍有未拥有遗物的稀有度
  补上。只有该玩家的个人稀有度全部耗尽时（宝箱则是本局已无人还剩未拥有遗物时）
  才保留原版头环。
- 「遗物奖励三选一」会在玩家选定前连续抽取多件。已经出现在当前选择界面上的
  遗物不会在同一次选择中被补回袋子，因此同一屏不会出现两件相同遗物。
- 循环顺序由本局种子、模型库和当前拥有情况重新计算。不写旁路存档，也不发额外
  网络消息。
- 没有设置项，也不依赖 BaseLib 或 RitsuLib。
- 在《杀戮尖塔 2》`0.114.0` 上验证。游戏内最低版本仍是 `0.113.1`。

这取代了未发布的「开局快照 + 旁路存档」方案。

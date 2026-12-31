# About this fork

This is an unofficial, modified copy of [EpinelPS](https://github.com/EpinelPS/EpinelPS), based on commit `56ffec9` (game client 154.8.6). It is maintained by Kells666 for personal use. Please don't report problems with it to the EpinelPS project.

- `main` is identical to the original project.
- `outpost-forge` has the changes listed here, made in December 2026. They were written with the help of Claude (AI). The original project doesn't accept AI-made contributions, so please don't send this code there.

Like the original, everything here is under the [GNU AGPL 3.0](LICENSE).

## What is different

- **Shops:** the normal, mileage and event shops open and sell, free packages can be claimed, paid gems cover a shortfall of free gems
- **Recruiting:** the newbie banner ends after its pull, costume box draws work
- **Rookie Arena:** playable against the game's own built-in teams, including tickets
- **Union:** creating a one-member union, shooting range, normal Union Raid with rewards and ranking
- **Interception:** quick battle, Anomaly Interception with rewards
- **Missions:** more daily, weekly, achievement and event missions count and pay
- **Quests and events:** side quests, Favorite Item missions with fights, archive events, event challenge stages, Day by Day rewards, 14-day comeback event
- **Dispatch board:** opens again after later academy lessons, right number of dispatches, unlocks and refresh price from the game tables, dispatches under way survive the daily reset
- **Characters and gear:** advise progress rewards, overload option lock and reroll, Synchro Device slot fix, Collection Item upgrades and the R to SR swap follow the game tables and cost no gold
- **Friends:** five pretend friends, so the social point missions can be finished
- **Main story:** outpost level-up reward shown after a stage, optional stages no longer count as the chapter boss, Story difficulty finishes main quests
- **Smaller fixes:** birthday, story bookmarks, jukebox, tower, profile page
- **Admin panel:** new design with a side menu, sign-in that lasts until you sign out or change the password, an events page that shows what each event contains, an item and currency editor, item name search on the mail page, character list and editor, Solo Raid boss choice, and buttons for map items, Lost Sectors, monthly cards, the comeback event and paid shop packs at every reset (off by default, no purchase involved)
- **One-click starter:** `StartNikke` opens the server and the launcher together

## Item names in the admin panel

The multi-language name search uses `EpinelPS/Data/AdminItemNames.json`. It is built from the game client's own text, so it is not included. The server builds and runs without it, but names it can't find are shown as their internal keys. The file maps each locale key to its names:

```json
{ "Locale_Item:example_name": { "Zh": "", "Tw": "", "En": "", "Ja": "", "Ko": "" } }
```

## Credits

Apart from the original EpinelPS authors, this fork uses or adapts code from:

| Author | Source | Used for |
| --- | --- | --- |
| RenzuuVEVO | [DigitalAdeel/EpinelPS](https://github.com/DigitalAdeel/EpinelPS/tree/Hybrid), branch `Hybrid` | Archive events, event quests, challenge stages, side quests, overload gear, bookmarks, tower, jukebox and many smaller fixes |
| Megumi | [megumiss/EpinelPS](https://github.com/megumiss/EpinelPS), also in `Hybrid` | Event shops, comeback event, login events |
| Pugss | `Hybrid` | Admin character editor |
| DigitalAdeel (Muhammad Adeel Abid) | [DigitalAdeel/EpinelPS](https://github.com/DigitalAdeel/EpinelPS) | Putting the `Hybrid` branch together, scenario list fix |
| kitanoki | [kitanoki/EpinelPS](https://github.com/kitanoki/EpinelPS) | Normal and mileage shop fix |
| muaddib1201 (MHYeung1201) | [muaddib1201/EpinelPS](https://github.com/muaddib1201/EpinelPS), branch `nikke/integration` | Costume box draws, free packages, Day by Day rewards, birthday, admin item names |

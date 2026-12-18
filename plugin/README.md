# Valheim UI Agent

Server-side BepInEx plugin installed by [Valheim Server UI](https://github.com/jonasthim/valheim-server-ui)
together with BepInEx. It exposes the running world to the manager over a
loopback-only HTTP API (bearer token written by the manager before each start)
and executes a fixed set of admin commands. Players need nothing installed for
live status, maps, or confirmed death counts. The optional
[Survival Client plugin](ValheimUI.SurvivalClient/README.md) adds killer and cause
details for deaths on clients that install it.

The [Dalinha event](../docs/DALINHA.md) runs entirely on the server.
Only administrators can start or cancel it. Run the isolated simulation
with `dotnet run --project plugin/Dalinha.Tests -c Release` from the repository root.

- `GET /v1/status`: players with positions, day, time of day, weather, global
  keys (progression only) and world modifiers.
- `GET /v1/events?since=N`: join/leave, executed commands and confirmed player deaths. Death events include world UID, character ID, day, biome and position. The plugin retains a death journal in `BepInEx/config/valheimui-agent/survival-events.jsonl` across restarts, and the manager stores those events for the Survival tab; historical coordinates are restricted to operators.
- `POST /v1/commands/{save|kick|ban|unban|broadcast|time|say|setkey|removekey|event|eventstop}`:
  results are `{"ok","message"}` plus an optional `data` object (see the
  contract in docs/ARCHITECTURE.md §20).
- `GET /v1/chat?since=N&limit=M`: shouts and normal chat the server relayed
  (never whispers); `GET /v1/catalog`: known global keys and the world's
  random events for pickers.
- `GET /v1/map/layers`: raw map layers (biome, height, forest) the manager
  draws the map from; `GET /v1/map/info`, `POST /v1/map/render`.
- `GET /v1/map/objects`: portals, ships, carts, tombstones, beds, shared
  pins, boss altars and other locations with display labels;
  `GET /v1/map/explored`: fog-of-war mask.

Commands are POSTs; a client that sends no `Content-Length` on a bodyless
POST gets `411 Length Required` from the .NET listener (`curl -X POST` alone
does that; add `-d ''`). The manager always sends it.

Configuration: `BepInEx/config/se.jonasthim.valheimui.agent.cfg`. The API only
listens on 127.0.0.1 unless `BindAddress` is changed. `[Chat] ServerName`
overrides the name the `say` command speaks as; empty uses the game's server
name.

A second, separate plugin, [Valheim UI Gameplay](ValheimUI.Gameplay/README.md),
ships alongside this one: opt-in gameplay tweaks (autofeed from sign-marked
chests, a per-raid on/off filter) with their own cfg file and Mods-tab card,
installed and updated the same way but independently enabled, disabled or
uninstalled — it has no effect on anything above.

## Dalinha • extensão local para o servidor

Na aba Eventos, o administrador pode iniciar ou abortar o julgamento de um personagem online. A extensão usa a sessão do servidor e os recursos nativos do jogo. Não distribua DLLs aos jogadores. O efeito climático depende dos eventos disponíveis no bioma. Leia o guia DALINHA.md do pacote antes de instalar numa instância de teste.

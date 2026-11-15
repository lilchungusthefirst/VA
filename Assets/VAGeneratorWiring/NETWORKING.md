# Generator synchronization contract

There is no network transport installed in this project. This module provides a transport-independent authoritative implementation, with the same general shape as the two existing puzzles. It does not create a lobby or connect players. One authority owns each puzzle/world session. Do not let clients modify authority state or the Puzzle 2 ledger.

## Ownership and actors

1. On host/server: `GeneratorPuzzleState.isAuthority = true`; reference the authoritative LanternPuzzleState.
2. Remote clients: set `isAuthority = false` before enabling the generator. No client may read a private offline save as the host's world state.
3. Every participant has a `GeneratorPlayer`. Set `actorId` from the authenticated connection identity before enable/register. Never use an actor string supplied inside a network request. IDs must be unique.
4. Only the locally owned actor has `localOwner = true`, its own local UI and enabled local F/E/Tab input owners. Disable the remote copies of existing input-reading behaviours (`CabinInteractor`, `mvmt`, hotbar/backpack/item-use readers as appropriate to your transport). Do not disable authority health simulation.
5. On the server, remote GeneratorPlayers stay enabled with `localOwner = false`. Assign `state.ValidateRemoteActor` to your authoritative life/grounded/climbing/world/pose validator. **Remote commands fail closed without this validator.** A disabled input-only `mvmt` does not supply authoritative remote movement state. Maintain an authoritative/interpolated camera transform for each interactor; its F raycast is reused for range/occlusion, even if that interactor's local Update is disabled.
6. Register each actor with `state.Register(actor)` after identity binding. Call `DisconnectActor(actor)` on disconnect/despawn before removing the actor. Changing an identity requires unregistering its old registration first.

## Request and snapshot route

Client `RequestRaised(GeneratorPlayer localActor, GeneratorRequest request)` → transport sends request + request ID → server resolves the sending connection to a registered actor → `ApplyAuthenticatedRequest(request, resolvedActor)` → correlated result reply.

Request fields are puzzle/session ID, expected revision, command kind and optional wire/terminal indices. No request can supply power, inventory flags, another actor's identity, or authoritative time. The server reads current Puzzle 2 ledger and Unity simulation time.

The adapter must reject other world/session/connection ownership, validate pose ownership, deduplicate request IDs before calling the state, apply per-connection rate limits, and correlate/ignore old replies. Commands run serially on Unity's main thread. Retry only as an explicit new player action after a stale/unavailable response; preserve IDs for retransmission of the same message.

Server `StateChanged(snapshot)` → reliably replicate the whole snapshot. On clients call `ApplyReplicaSnapshot(snapshot)` only from authenticated authority messages. Send a full snapshot on join/reconnect. Before the first baseline of a new session, call `BeginReplicaSession(authoritySnapshot.sessionId)`; discard buffered old-session messages. Wrong-session snapshots are rejected, not used to reset a replica.

Send correlated rejection/results to `ReceiveRequestOutcome(localActorId, result)` on the requesting client. Only a snapshot commits installed parts/wiring/power; an Accepted reply never powers anything by itself. `WrongWire` replies provide the buzzer/status even when no previous connection existed. A replica snapshot updates persistent presentation; initial baselines and revision jumps do not replay historical start/install sounds. Transient audio delivery to other clients can be added as deduplicated transport events if every event must be heard.

## Held lever and time

F press begins holding through the existing interaction action. The owner sends a heartbeat every 0.2 seconds while it remains alive, grounded, aimed at the lever and holding F. Authority lease expiry is **0.75 simulation seconds**. Release, loss of aim/range, death or disconnect clears holding and aborts an incomplete startup.

The holder must have held for **1.5 seconds** before a different actor starts. Both participants remain eligible/aimed at their own controls for **2 seconds** while starting. Authority revalidates participants before every command and tick. No client clock participates in validation.

Heartbeat/end-hold tolerate older revisions; future revisions remain invalid. Start also tolerates an older revision because heartbeat updates may have advanced state in transit, but it rechecks all current rules on the server. Parts and wiring edits require the current revision. Startup completion is permanent for the current session.

Transport heartbeats require authenticated sender ownership just like commands. A public actorId field is configuration, not authentication. A local two-actor model test is not an online co-op test.

## Save and new session

Default behavior is fresh progress per Play session. `GeneratorModel.Restore()` is an optional initial trusted restore API; it clears transient holds/startup. A future world save service must coordinate Puzzle 2 rewards and generator installation/power in the same world. Never invoke Restore from a client message. Recreate sessions/replicas on world reset; do not replicate a revision-zero reset as an ordinary update in the old session.

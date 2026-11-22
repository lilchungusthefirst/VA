using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;
using VAFieldMap;
using VAHealth;
using VAHotbar;
using VAInventoryDragDrop;
using VALockedCabin;
using VALanternSymbols;
using VAGeneratorWiring;
using VARadioSignal;
using VARouteDiscoveries;
using VAPause;

namespace VAMultiplayer
{
    public sealed class VANetworkWorld : IDisposable
    {
        public bool Initialized { get; private set; }
        public bool HasBaseline { get; private set; }
        public mvmt Player { get; private set; }
        public HotbarController Hotbar { get; private set; }
        public BackpackDragDrop Backpack { get; private set; }
        public CabinInteractor Interactor { get; private set; }
        public RadioPuzzleState Radio { get; private set; }
        public GeneratorPuzzleState Generator { get; private set; }
        public LanternPuzzleState LanternPuzzle { get; private set; }
        public VAPauseMenu Pause { get; private set; }
        private readonly VANetworkSession session;
        private VAMultiplayerConfig Config => session.Config;
        private bool Host => session.IsHost;
        private PlayerHealth health;
        private HealthConsumables consumables;
        private LanternController lantern;
        private CabinSharedState cabin;
        private CabinQuestProgress quests;
        private GeneratorPlayer generatorPlayer;
        private RadioPlayer radioPlayer;
        private TrailMomentDirector trail;
        private VANetworkAvatar partner;
        private GeneratorPlayer remoteGenerator;
        private RadioPlayer remoteRadio;
        private CabinInteractor remoteInteractor;
        private readonly Dictionary<string, HotbarPickup> pickups = new Dictionary<string, HotbarPickup>();
        private readonly HashSet<string> collected = new HashSet<string>();
        private bool applying, dirty, holding, previousMovement, previousHotbar, disposed;
        private float previousScale, nextWorldAt;
        private long poseSequence, lastPoseSequence;
        private double lastPoseAt;
        private int healthRevision, lastBooks;
        private Vector3 spawn;
        private NetPose partnerPose;
        private VAReviveHUD reviveHud;
        public const float ReviveHealth = 35f, ReviveDistance = 2f;
        public VANetworkWorld(VANetworkSession owner) { session = owner; }

        public void BindScene()
        {
            Pause = UnityEngine.Object.FindAnyObjectByType<VAPauseMenu>();
            Player = Pause.movement; health = Pause.health; Hotbar = Pause.hotbar; Backpack = Pause.backpack;
            Interactor = UnityEngine.Object.FindAnyObjectByType<CabinInteractor>();
            consumables = Player.GetComponent<HealthConsumables>();
            consumables.NetworkUse = UseSelected;
            reviveHud = Player.gameObject.AddComponent<VAReviveHUD>(); reviveHud.Bind(this, session);
            lantern = UnityEngine.Object.FindAnyObjectByType<LanternController>();
            cabin = UnityEngine.Object.FindAnyObjectByType<CabinSharedState>();
            quests = UnityEngine.Object.FindAnyObjectByType<CabinQuestProgress>();
            Generator = UnityEngine.Object.FindAnyObjectByType<GeneratorPuzzleState>();
            Radio = UnityEngine.Object.FindAnyObjectByType<RadioPuzzleState>();
            LanternPuzzle = UnityEngine.Object.FindAnyObjectByType<LanternPuzzleState>();
            generatorPlayer = UnityEngine.Object.FindAnyObjectByType<GeneratorPlayer>();
            radioPlayer = UnityEngine.Object.FindAnyObjectByType<RadioPlayer>();
            trail = UnityEngine.Object.FindAnyObjectByType<TrailMomentDirector>();
            spawn = Player.transform.position;
            cabin.localAuthority = Host; LanternPuzzle.isAuthority = Host; Generator.isAuthority = Host; Radio.isAuthority = Host;
            // Online sessions always use the original two-person puzzle requirements.
            Generator.soloTesting = false; Radio.soloTesting = false;
            if (Host) { Generator.BeginOnlineAuthority(); Radio.BeginOnlineAuthority(); }
            Pause.keepWorldRunning = true;
            Pause.onlineExitMessage = Host ? "Leaving ends the session\nfor both players." : "You can reconnect while\nthe host keeps playing.";
            Generator.Unregister(generatorPlayer); Radio.Unregister(radioPlayer);
            generatorPlayer.actorId = radioPlayer.actorId = Host ? "host" : "guest";
            Generator.Register(generatorPlayer); Radio.Register(radioPlayer);
            Generator.ValidateRemoteActor = actor => actor == remoteGenerator && CanRemoteAct();
            Radio.ValidateRemoteActor = actor => actor == remoteRadio && CanRemoteAct();
            foreach (var pickup in UnityEngine.Object.FindObjectsByType<HotbarPickup>())
            {
                var tag = pickup.GetComponent<VANetworkPickupId>();
                if (tag == null || string.IsNullOrEmpty(tag.id)) { Debug.LogError("Missing network pickup identity: " + pickup.name); continue; }
                if (pickups.ContainsKey(tag.id)) throw new InvalidOperationException("Duplicate network pickup identity.");
                pickups.Add(tag.id, pickup);
                var captured = pickup; pickup.CollectionHandler = actor => Collect(captured, actor);
            }
            cabin.StateChanged += CabinChanged;
            LanternPuzzle.StateChanged += LanternChanged;
            Generator.StateChanged += GeneratorChanged;
            Radio.StateChanged += RadioChanged;
            quests.Changed += BooksChanged;
            if (trail != null) { trail.isAuthority = Host; trail.MomentStarted += MomentStarted; }
            if (!Host)
            {
                cabin.CodeRequested += RequestCode;
                LanternPuzzle.RequestRaised += RequestLantern;
                Generator.RequestRaised += RequestGenerator;
                Radio.RequestRaised += RequestRadio;
                consumables.NetworkUse = UseSelected;
            }
            if (Host && session.PartnerConnected) PartnerJoined();
            dirty = Host;
        }
        public void Tick()
        {
            if (disposed || Player == null) return;
            if (!Initialized && Backpack.Store != null)
            {
                Initialized = true; Backpack.Store.Changed += InventoryChanged;
                lastBooks = quests.ReadMask;
            }
            if (partner != null) partner.Tick(Time.unscaledDeltaTime, Hotbar.playerCamera);
            if (Host && dirty && session.GuestReady && session.PartnerConnected && Time.unscaledTime >= nextWorldAt)
            {
                nextWorldAt = Time.unscaledTime + .1f; dirty = false;
                session.SendGuest("world", Snapshot(false));
            }
        }
        public NetPose LocalPose()
        {
            return new NetPose
            {
                position = Player.transform.position, rotation = Player.transform.rotation,
                eye = Hotbar.playerCamera.transform.position, view = Hotbar.playerCamera.transform.rotation,
                health = health.CurrentHealth, healthRevision = healthRevision,
                lantern = lantern.IsEmitting, busy = !Hotbar.inputEnabled || !Player.enabled,
                climbing = Player.IsClimbing, ready = !holding, sequence = ++poseSequence
            };
        }
        public void ReceivePose(NetPose pose)
        {
            if (!ValidPose(pose) || pose.sequence <= lastPoseSequence) return;
            if (Host && !session.TestMode && session.GuestPose != null && lastPoseAt > 0)
            {
                double elapsed = Math.Min(5, Time.realtimeSinceStartupAsDouble - lastPoseAt);
                if (Vector3.Distance(pose.position, session.GuestPose.position) > 8 + (float)elapsed * 14) return;
            }
            lastPoseSequence = pose.sequence; lastPoseAt = Time.realtimeSinceStartupAsDouble;
            if (Host)
            {
                if (pose.healthRevision == session.GuestInventory.healthRevision)
                    session.GuestInventory.health = Mathf.Min(session.GuestInventory.health, pose.health);
                pose.health = session.GuestInventory.health;
                session.GuestPose = pose;
            }
            if (partner == null) CreatePartner();
            partnerPose = pose; partner.SetPose(pose);
        }
        private static bool Finite(float x) => !float.IsNaN(x) && !float.IsInfinity(x);
        private static bool Finite(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z) && v.sqrMagnitude < 1e12f;
        private static bool ValidRotation(Quaternion q)
        {
            if (!Finite(q.x) || !Finite(q.y) || !Finite(q.z) || !Finite(q.w)) return false;
            float magnitude = q.x*q.x + q.y*q.y + q.z*q.z + q.w*q.w;
            return magnitude > .8f && magnitude < 1.2f;
        }
        private static bool ValidPose(NetPose p) => p != null && Finite(p.position) && Finite(p.eye) &&
            ValidRotation(p.rotation) && ValidRotation(p.view) && Finite(p.health) && p.health >= 0 && p.health <= 100 &&
            Vector3.Distance(p.eye, p.position) <= (p.busy ? 12 : 1.5f);
        private bool CanRemoteAct()
        {
            var p = session.GuestPose;
            if (!Host || !session.PartnerConnected || !session.GuestReady || p == null || p.health <= 0 || p.climbing ||
                Time.realtimeSinceStartupAsDouble - lastPoseAt > 2 || Time.timeScale <= 0 || Vector3.Distance(p.eye,p.position)>1.5f) return false;
            return Physics.Raycast(p.position + Vector3.up*.08f, Vector3.down, out var hit, .9f, Player.groundMask, QueryTriggerInteraction.Ignore) && hit.normal.y > .5f;
        }
        private void CreatePartner()
        {
            if (partner != null) return;
            partner = new VANetworkAvatar(Config, Player.GetComponent<CapsuleCollider>().bounds.size.y, Host ? "PLAYER 2" : "PLAYER 1", Host);
            if (!Host) return;
            var root = partner.Root;
            root.SetActive(false);
            remoteInteractor = root.AddComponent<CabinInteractor>(); remoteInteractor.enabled = false;
            remoteInteractor.playerCamera = partner.Eye; remoteInteractor.playerRoot = root.transform;
            remoteInteractor.interactionDistance = Interactor.interactionDistance; remoteInteractor.raycastLayers = Interactor.raycastLayers;
            remoteGenerator = root.AddComponent<GeneratorPlayer>();
            remoteGenerator.localOwner = false; remoteGenerator.actorId = "guest"; remoteGenerator.interactor = remoteInteractor; remoteGenerator.puzzle = Generator;
            remoteRadio = root.AddComponent<RadioPlayer>();
            remoteRadio.localOwner = false; remoteRadio.actorId = "guest"; remoteRadio.interactor = remoteInteractor; remoteRadio.puzzle = Radio;
            root.SetActive(true);
            Generator.Register(remoteGenerator); Radio.Register(remoteRadio);
        }
        public void PartnerJoined()
        {
            if (!Host) return;
            lastPoseSequence = 0; lastPoseAt = 0;
            CreatePartner();
            if (session.GuestPose == null)
            {
                Vector3 position = spawn + Player.transform.right * 1.35f;
                session.GuestPose = new NetPose { position = position, eye = position + (Hotbar.playerCamera.transform.position - Player.transform.position),
                    rotation = Player.transform.rotation, view = Hotbar.playerCamera.transform.rotation, health = 100 };
            }
            partner.SetPose(session.GuestPose, true);
        }
        public void PartnerLeft()
        {
            if (remoteGenerator != null) Generator.DisconnectActor(remoteGenerator);
            if (remoteRadio != null) Radio.DisconnectActor(remoteRadio);
            if (partner != null) partner.Dispose(); partner = null; remoteGenerator = null; remoteRadio = null; remoteInteractor = null;
            dirty = true;
        }
        private NetWorldSnapshot Snapshot(bool baseline)
        {
            return new NetWorldSnapshot { baseline = baseline, cabin = cabin.Snapshot, lantern = LanternPuzzle.Snapshot,
                generator = Generator.Snapshot, radio = Radio.Snapshot, collected = collected.ToArray(),
                inventory = baseline ? session.GuestInventory : null,
                restorePose = baseline ? session.GuestPose : null, partner = LocalPose(), books = quests.ReadMask,
                lastRadioSequence = session.LastRadioSequence,
                moments = baseline && trail != null ? trail.moments.Where(m=>m!=null&&m.HasPlayed).Select(m=>new NetMoment{
                    id=m.momentId,elapsed=m.Elapsed,historical=!m.IsPlaying}).ToArray() : null };
        }
        public void SendBaseline() { if (Host && Initialized) session.SendGuest("world", Snapshot(true)); }
        public void Apply(NetWorldSnapshot state)
        {
            if (Host || state == null || state.cabin.puzzleId != cabin.puzzleId || state.generator == null || state.radio == null || state.lantern == null) return;
            if (!HasBaseline && !state.baseline) return;
            if (!HasBaseline)
            {
                Generator.BeginReplicaSession(state.generator.sessionId);
                Radio.BeginReplicaSession(state.radio.sessionId);
                Radio.ResumeLocalRequestSequence(radioPlayer, state.lastRadioSequence);
            }
            bool accepted = cabin.ApplySnapshot(state.cabin);
            accepted &= LanternPuzzle.ApplyReplicaSnapshot(state.lantern);
            bool continuous = HasBaseline && !state.baseline;
            accepted &= Generator.ApplyReplicaSnapshot(state.generator, continuous);
            accepted &= Radio.ApplyReplicaSnapshot(state.radio, continuous);
            if (!accepted) { session.SetError("Could not synchronize the world. Both players need the same game version."); return; }
            if (state.collected != null) foreach (string id in state.collected)
            {
                collected.Add(id);
                if (pickups.TryGetValue(id, out var p) && p != null) p.MarkCollected();
            }
            applying = true;
            for (int i=0;i<4;i++) if ((state.books & (1<<i))!=0) quests.RecordBook(i);
            applying = false; lastBooks = quests.ReadMask;
            // JsonUtility expands null serializable classes to default instances.
            // Only a baseline carries inventory; regular world updates must never clear it.
            if (state.baseline && state.inventory != null) ApplyInventory(state.inventory);
            if (!HasBaseline && state.restorePose != null) RestorePose(state.restorePose);
            if (state.moments != null) foreach (var moment in state.moments) ApplyMoment(moment);
            HasBaseline = true;
            if (partner == null) CreatePartner();
            if (state.partner != null) { partnerPose = state.partner; partner.SetPose(state.partner); }
        }
        public void RestorePose(NetPose pose)
        {
            if (!ValidPose(pose)) return;
            Vector3 euler = pose.view.eulerAngles;
            Player.RestoreNetworkPose(pose.position, pose.rotation.eulerAngles.y, Mathf.DeltaAngle(0, euler.x));
            health.ResetFallTracking();
        }
        public void ApplyInventory(NetInventory inventory)
        {
            if (Host || inventory == null || inventory.slots == null || inventory.slots.Length != 24 || Backpack.Store == null) return;
            var items = new item_behaviour[24];
            for (int i=0;i<24;i++)
            {
                items[i] = Config.ItemFor(inventory.slots[i]);
                if (!string.IsNullOrEmpty(inventory.slots[i]) && items[i] == null) { session.SetError("The two game versions have different items."); return; }
            }
            applying = true;
            Backpack.Store.ApplyNetworkSnapshot(items);
            Hotbar.SelectSlot(Mathf.Clamp(inventory.selected,0,3));
            if (health.IsUnconscious && inventory.health > 0 && inventory.healthRevision > healthRevision) ReviveLocal(inventory.health);
            else if (inventory.health > health.CurrentHealth) health.Heal(inventory.health - health.CurrentHealth);
            else if (inventory.health < health.CurrentHealth) health.TakeDamage(health.CurrentHealth - inventory.health);
            healthRevision = inventory.healthRevision;
            applying = false;
        }
        private NetInventory LocalInventory()
        {
            var result = new NetInventory { selected = Hotbar.SelectedIndex, health = health.CurrentHealth, healthRevision = healthRevision };
            for(int i=0;i<24;i++)result.slots[i] = Config.Id(Backpack.Store.Get(i));
            return result;
        }
        private void InventoryChanged()
        {
            if (Host || applying || !HasBaseline || !Initialized) return;
            session.SendHost("layout", new NetCommand { inventory = LocalInventory() });
        }
        private bool Collect(HotbarPickup pickup, HotbarController owner)
        {
            if (owner != Hotbar || session.State != VANetworkSession.Stage.Playing || pickup == null) return false;
            string id = pickup.GetComponent<VANetworkPickupId>().id;
            if (collected.Contains(id)) return false;
            if (Host)
            {
                if (!pickup.CollectLocally(owner)) return false;
                collected.Add(id); dirty = true; return true;
            }
            session.SendHost("pickup", new NetCommand { target=id,pose=LocalPose() });
            return false;
        }
        private bool UseSelected(item_behaviour item)
        {
            if (item != null && item == Config.smellingSalts)
            {
                if (session.State != VANetworkSession.Stage.Playing || health.IsUnconscious) return true;
                if (Host) ReviveGuest();
                else if (HasBaseline) session.SendHost("revive", new NetCommand {slot=20+Hotbar.SelectedIndex,target=Config.Id(item),pose=LocalPose()});
                return true;
            }
            if (Host || (item != consumables.proteinBarItem && item != consumables.waterBottleItem)) return false;
            if (session.State == VANetworkSession.Stage.Playing && HasBaseline)
                session.SendHost("consume", new NetCommand { slot=20+Hotbar.SelectedIndex,target=Config.Id(item),pose=LocalPose() });
            return true;
        }
        private void RequestCode(string code) => session.SendHost("cabin",new NetCommand{text=code,pose=LocalPose()});
        private void RequestLantern(LanternPuzzleRequest request) => session.SendHost("lantern",new NetCommand{lantern=request,pose=LocalPose()});
        private void RequestGenerator(GeneratorPlayer actor,GeneratorRequest request) => session.SendHost("generator",new NetCommand{generator=request,pose=LocalPose()});
        private void RequestRadio(RadioPlayer actor,RadioRequest request) => session.SendHost("radio",new NetCommand{radio=request,pose=LocalPose()});
        private void BooksChanged()
        {
            if (Host) { dirty=true; return; }
            if (applying || !HasBaseline) return;
            int added=quests.ReadMask & ~lastBooks;lastBooks=quests.ReadMask;
            for(int i=0;i<4;i++)if((added&(1<<i))!=0)session.SendHost("book",new NetCommand{slot=i,pose=LocalPose()});
        }
        public void Command(NetEnvelope envelope)
        {
            if (!Host || !Initialized) return;
            NetCommand request;
            try { request=JsonUtility.FromJson<NetCommand>(envelope.data); } catch { return; }
            if(request==null)return;
            if(request.pose!=null)ReceivePose(request.pose);
            switch(envelope.kind)
            {
                case "layout":
                    if(ValidLayout(request.inventory))
                    {session.GuestInventory.slots=(string[])request.inventory.slots.Clone();session.GuestInventory.selected=Mathf.Clamp(request.inventory.selected,0,3);}
                    else SendInventory();
                    break;
                case "pickup":CollectForGuest(request);break;
                case "consume":ConsumeForGuest(request);break;
                case "revive":ReviveHost(request);break;
                case "cabin":
                    var lockTarget=CanRemoteAct()?remoteInteractor.FindTarget():null;
                    var lockResult=lockTarget!=null&&lockTarget.kind==CabinInteractable.InteractionKind.CodeLock&&lockTarget.state==cabin
                        ?cabin.SubmitAuthoritative(request.text):CabinSubmitResult.Unavailable;
                    SendReply("cabin",(int)lockResult,envelope.sequence);break;
                case "lantern":
                    var seen=CanRemoteAct()?remoteInteractor.FindTarget():null;
                    bool allowed=seen!=null&&seen.kind==CabinInteractable.InteractionKind.Action&&seen.action!=null&&seen.action.CanInteract(remoteInteractor)&&request.lantern!=null;
                    if(allowed)
                    {
                        if(request.lantern.kind==LanternPuzzleRequestKind.Switch)allowed=seen.action is StoneSwitch stone&&stone.symbolIndex==request.lantern.value;
                        else allowed=seen.action is LanternRewardPickup reward&&reward.rewardIndex==request.lantern.value;
                    }
                    var lightResult=allowed?LanternPuzzle.ApplyRequest(request.lantern):LanternPuzzleOutcome.Unavailable;
                    SendReply("lantern",(int)lightResult,envelope.sequence);break;
                case "generator":
                    var generatorResult=remoteGenerator!=null?Generator.ApplyAuthenticatedRequest(request.generator,remoteGenerator):GeneratorResult.Unavailable;
                    SendReply("generator",(int)generatorResult,envelope.sequence);break;
                case "radio":
                    if(request.radio!=null)session.LastRadioSequence=Math.Max(session.LastRadioSequence,request.radio.sequence);
                    var radioResult=remoteRadio!=null?Radio.ApplyAuthenticatedRequest(request.radio,remoteRadio):RadioResult.Unavailable;
                    SendReply("radio",(int)radioResult,envelope.sequence);break;
                case "book":
                    if(request.slot<0||request.slot>=4||session.GuestPose==null||session.GuestPose.health<=0)break;
                    bool bookNearby=UnityEngine.Object.FindObjectsByType<CabinBookView>().Any(b=>b.clueIndex==request.slot&&
                        Vector3.Distance(session.GuestPose.position,b.transform.position)<Interactor.interactionDistance+1);
                    if(bookNearby)
                    {quests.RecordBook(request.slot);session.GuestBooks|=1<<request.slot;dirty=true;}
                    break;
            }
        }
        private bool ValidLayout(NetInventory requested)
        {
            if(requested?.slots==null||requested.slots.Length!=24)return false;
            var counts=new Dictionary<string,int>();
            foreach(var item in session.GuestInventory.slots)if(!string.IsNullOrEmpty(item)){counts.TryGetValue(item,out int n);counts[item]=n+1;}
            foreach(var item in requested.slots)if(!string.IsNullOrEmpty(item))
            {if(!counts.TryGetValue(item,out int n)||n<1)return false;counts[item]=n-1;}
            return counts.Values.All(n=>n==0);
        }
        private void CollectForGuest(NetCommand request)
        {
            if(!CanRemoteAct()||string.IsNullOrEmpty(request.target)||collected.Contains(request.target)||
                !pickups.TryGetValue(request.target,out var pickup)||pickup==null||pickup.IsCollected)return;
            var p=session.GuestPose;
            if(Vector3.Distance(p.eye,pickup.transform.position)>Hotbar.pickupDistance+1)return;
            var hits=Physics.RaycastAll(p.eye,p.view*Vector3.forward,Hotbar.pickupDistance,Hotbar.raycastLayers,QueryTriggerInteraction.Ignore);
            Array.Sort(hits,(a,b)=>a.distance.CompareTo(b.distance));
            var first=hits.FirstOrDefault(h=>!h.transform.IsChildOf(partner.Root.transform));
            if(first.collider==null||first.collider.GetComponentInParent<HotbarPickup>()!=pickup)return;
            int slot=-1;
            for(int i=20;i<24;i++)if(string.IsNullOrEmpty(session.GuestInventory.slots[i])){slot=i;break;}
            if(slot<0)for(int i=0;i<20;i++)if(string.IsNullOrEmpty(session.GuestInventory.slots[i])){slot=i;break;}
            if(slot<0){SendReply("notice",0,0,"Your inventory is full.");return;}
            string item=Config.Id(pickup.item);if(string.IsNullOrEmpty(item))return;
            session.GuestInventory.slots[slot]=item;
            if(slot>=20)session.GuestInventory.selected=slot-20;
            session.GuestInventory.revision++;collected.Add(request.target);pickup.MarkCollected();dirty=true;SendInventory();
        }
        private void ConsumeForGuest(NetCommand request)
        {
            var inv=session.GuestInventory;
            if(!CanRemoteAct()||request.slot<20||request.slot>=24||string.IsNullOrEmpty(request.target)||inv.slots[request.slot]!=request.target)return;
            var item=Config.ItemFor(request.target);
            float amount=item==consumables.proteinBarItem?consumables.proteinBarHealing:item==consumables.waterBottleItem?consumables.waterBottleHealing:0;
            if(amount<=0||inv.health<=0||inv.health>=100)return;
            inv.slots[request.slot]="";inv.revision++;inv.healthRevision++;inv.health=Mathf.Min(100,inv.health+amount);
            if(session.GuestPose!=null){session.GuestPose.health=inv.health;session.GuestPose.healthRevision=inv.healthRevision;}
            SendInventory();
        }
        public string RevivalHint
        {
            get
            {
                if (session.State != VANetworkSession.Stage.Playing || Pause.IsOpen || holding) return "";
                var other = Host ? session.GuestPose : partnerPose;
                if (health.IsUnconscious)
                    return session.PartnerConnected && other != null && other.health > 0
                        ? "YOU ARE UNCONSCIOUS\nYour partner can revive you with smelling salts."
                        : "NO PARTNER AVAILABLE TO REVIVE YOU\n[ESC] Return to menu to start a new adventure.";
                if (!session.PartnerConnected || other == null || other.health > 0) return "";
                return Hotbar.SelectedItem == Config.smellingSalts
                    ? "PARTNER DOWN - SMELLING SALTS\nGet close, look at your partner, then press [E]."
                    : "PARTNER DOWN\nSelect smelling salts in your hotbar to revive them.";
            }
        }
        private bool RevivalReach(NetPose actor, NetPose fallen, Transform actorRoot)
        {
            if (actor == null || fallen == null || actor.health <= 0 || actor.busy || !actor.ready || fallen.health > 0 ||
                Vector3.Distance(actor.position, fallen.position) > ReviveDistance) return false;
            Vector3 aim = fallen.position;
            Vector3 direction = aim - actor.eye;
            if (direction.sqrMagnitude > .04f && Vector3.Dot(actor.view * Vector3.forward, direction.normalized) < .45f) return false;
            foreach (var hit in Physics.RaycastAll(actor.eye, direction.normalized, direction.magnitude, Hotbar.raycastLayers, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform.IsChildOf(Player.transform) || (partner != null && hit.transform.IsChildOf(partner.Root.transform))) continue;
                return false;
            }
            return true;
        }
        private void ReviveLocal(float amount)
        {
            if (Pause.IsOpen) { Pause.enabled = false; Pause.enabled = true; }
            if (health.Revive(amount))
            {
                Player.enabled = true;
                Hotbar.inputEnabled = true;
                session.Menu.Toast("Your partner revived you. 35 health restored.");
            }
        }
        private void ReviveGuest()
        {
            var inv = session.GuestInventory;
            if (!session.PartnerConnected || !session.GuestReady || Time.realtimeSinceStartupAsDouble-lastPoseAt > 2 ||
                inv.health > 0 || Hotbar.SelectedItem != Config.smellingSalts || !RevivalReach(LocalPose(),session.GuestPose,Player.transform))
            { session.Menu.Toast("Look at your unconscious partner within 2 metres."); return; }
            // Commit the single item before publishing the revival.
            Hotbar.Slots.SetAt(Hotbar.SelectedIndex,null,false);
            inv.health = ReviveHealth; inv.healthRevision++; inv.revision++;
            session.GuestPose.health=inv.health; session.GuestPose.healthRevision=inv.healthRevision;
            Hotbar.Slots.NotifyChanged(); SendInventory();
            session.Menu.Toast("Partner revived. One smelling salts bottle used.");
        }
        private void ReviveHost(NetCommand request)
        {
            var inv=session.GuestInventory;
            if (session.State != VANetworkSession.Stage.Playing || !CanRemoteAct() || !health.IsUnconscious ||
                request.slot<20 || request.slot>=24 || string.IsNullOrEmpty(request.target) ||
                inv.slots[request.slot]!=request.target || Config.ItemFor(request.target)!=Config.smellingSalts ||
                !RevivalReach(session.GuestPose,LocalPose(),partner.Root.transform))
            { SendReply("notice",0,0,"Look at your unconscious partner within 2 metres."); return; }
            inv.slots[request.slot]=""; inv.revision++;
            ReviveLocal(ReviveHealth); healthRevision++;
            SendInventory(); SendReply("notice",0,0,"Partner revived. One smelling salts bottle used.");
        }
        private void SendInventory()=>session.SendGuest("inventory",session.GuestInventory);
        private void SendReply(string kind,int result,long sequence,string message=null)=>session.SendGuest("reply",new NetReply{kind=kind,result=result,sequence=sequence,message=message});
        public void Reply(NetReply reply)
        {
            if(Host||reply==null)return;
            switch(reply.kind)
            {
                case "cabin":Interactor.ReceiveSubmitResult(cabin,(CabinSubmitResult)reply.result);break;
                case "lantern":LanternPuzzle.ReceiveRequestOutcome((LanternPuzzleOutcome)reply.result);break;
                case "generator":Generator.ReceiveRequestOutcome(generatorPlayer.actorId,(GeneratorResult)reply.result);break;
                case "radio":Radio.ReceiveRequestOutcome(radioPlayer.actorId,(RadioResult)reply.result);break;
                case "notice":session.Menu.Toast(reply.message);break;
            }
        }
        private void MomentStarted(string id,double start)
        {if(Host)session.SendGuest("moment",new NetMoment{id=id,elapsed=0,historical=false});}
        public void ApplyMoment(NetMoment moment)
        {if(!Host&&moment!=null&&trail!=null)trail.ApplySharedMoment(moment.id,moment.elapsed,moment.historical);}
        private void CabinChanged(CabinSnapshot value){if(Host)dirty=true;}
        private void LanternChanged(LanternPuzzleSnapshot value){if(Host)dirty=true;}
        private void GeneratorChanged(GeneratorSnapshot value){if(Host)dirty=true;}
        private void RadioChanged(RadioSnapshot value){if(Host)dirty=true;}
        public void HoldForConnection(bool hold)
        {
            if(disposed||Player==null||hold==holding)return;
            if(hold)
            {
                previousMovement=Player.enabled;previousHotbar=Hotbar.inputEnabled;previousScale=Time.timeScale;
                Player.enabled=false;Hotbar.inputEnabled=false;Time.timeScale=0;holding=true;
                Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
                session.Menu.ShowWaiting(session.State==VANetworkSession.Stage.Disconnected?"Connection lost":"Waiting for your partner...");
            }
            else
            {
                holding=false;Time.timeScale=previousScale>0?previousScale:1;
                if(!health.IsUnconscious){Player.enabled=previousMovement;Hotbar.inputEnabled=previousHotbar;Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;}
                session.Menu.HideWaiting();
            }
        }
        public void Dispose()
        {
            if(disposed)return;
            HoldForConnection(false);disposed=true;
            if(cabin!=null){cabin.StateChanged-=CabinChanged;cabin.CodeRequested-=RequestCode;}
            if(LanternPuzzle!=null){LanternPuzzle.StateChanged-=LanternChanged;LanternPuzzle.RequestRaised-=RequestLantern;}
            if(Generator!=null){Generator.StateChanged-=GeneratorChanged;Generator.RequestRaised-=RequestGenerator;Generator.ValidateRemoteActor=null;}
            if(Radio!=null){Radio.StateChanged-=RadioChanged;Radio.RequestRaised-=RequestRadio;Radio.ValidateRemoteActor=null;}
            if(quests!=null)quests.Changed-=BooksChanged;
            if(trail!=null)trail.MomentStarted-=MomentStarted;
            if(Backpack!=null&&Backpack.Store!=null)Backpack.Store.Changed-=InventoryChanged;
            if(consumables!=null)consumables.NetworkUse=null;
            foreach(var pickup in pickups.Values)if(pickup!=null)pickup.CollectionHandler=null;
            if(partner!=null)partner.Dispose();
            if(reviveHud!=null)UnityEngine.Object.Destroy(reviveHud);
        }
    }
}

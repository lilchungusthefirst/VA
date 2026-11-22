using System;
using UnityEngine;
using UnityEngine.Video;
using VALockedCabin;
using VALanternSymbols;
using VAGeneratorWiring;
using VARadioSignal;

namespace VAMultiplayer
{
    public sealed class VAMultiplayerConfig : ScriptableObject
    {
        [Serializable] public class Item { public string id; public item_behaviour asset; }
        public string gameplayScene = "Assets/_Recovery/0 (1).unity";
        public string menuScene = "Assets/VAMainMenu/Scenes/MainMenu.unity";
        public Font font;
        public Sprite panel, button;
        public AudioClip click;
        public VideoClip intro;
        public GameObject partnerPrefab;
        public item_behaviour smellingSalts;
        public Item[] items = Array.Empty<Item>();
        public string Id(item_behaviour item)
        {
            if (item != null) foreach (var entry in items) if (entry.asset == item) return entry.id;
            return "";
        }
        public item_behaviour ItemFor(string id)
        {
            if (!string.IsNullOrEmpty(id)) foreach (var entry in items) if (entry.id == id) return entry.asset;
            return null;
        }
    }
    [Serializable] public class NetHello { public int protocol = 2; public string token; }
    [Serializable] public class NetEnvelope { public string kind, data; public long sequence; }
    [Serializable] public class NetWelcome { public string token, code; public bool started; }
    [Serializable] public class NetPose
    {
        public Vector3 position, eye;
        public Quaternion rotation, view;
        public float health = 100;
        public bool lantern, busy, climbing, ready;
        public int healthRevision;
        public long sequence;
    }
    [Serializable] public class NetInventory
    {
        public string[] slots = new string[24];
        public int selected, revision, healthRevision;
        public float health = 100;
    }
    [Serializable] public class NetMoment { public string id; public float elapsed; public bool historical; }
    [Serializable] public class NetWorldSnapshot
    {
        public CabinSnapshot cabin;
        public LanternPuzzleSnapshot lantern;
        public GeneratorSnapshot generator;
        public RadioSnapshot radio;
        public string[] collected;
        public NetInventory inventory;
        public NetPose partner;
        public NetPose restorePose;
        public NetMoment[] moments;
        public long lastRadioSequence;
        public int books;
        public bool baseline;
    }
    [Serializable] public class NetCommand
    {
        public string target, text;
        public int slot, revision;
        public NetPose pose;
        public GeneratorRequest generator;
        public RadioRequest radio;
        public LanternPuzzleRequest lantern;
        public NetInventory inventory;
    }
    [Serializable] public class NetReply { public string kind, message; public int result; public long sequence; }
}

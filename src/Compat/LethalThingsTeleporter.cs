using System;
using System.Collections.Generic;
using System.Reflection;
using GoodForBusiness.Core;
using GoodForBusiness.Logic.SoftMods;
using GoodForBusiness.Slimes;
using HarmonyLib;
using Unity.Netcode;
using UnityEngine;

namespace GoodForBusiness.Compat
{
    /// <summary>
    /// The LethalThings Reloaded teleporter trap catches a creature by its EnemyAICollisionDetect and moves it with a plain
    /// transform write. A slime drives its own body, so the next hop would undo that, and clients would never see it.
    /// The trap keeps its trigger, its pick of the spot, its sounds and its cooldown. This file only (1) keeps a slime that
    /// must not go from starting a teleport and (2) hands the trap's spot to the slime's own host move.
    /// The trap ignores items, so <see cref="TeleporterPadBabies"/> reads the pad for baby slimes through the accessors here.
    /// Only the Reloaded package is covered. The original LethalThings runs its creature path on every peer.
    /// </summary>
    internal static class LethalThingsTeleporter
    {
        public const string Guid = "HQ_Team.LethalThingsReloaded.Internals";
        private static readonly SoftLink Link = SoftMods.For(ModSpecs.LethalThings);
        private const string Fallback = "none: the pad moves players and other monsters as it did";
        private static readonly HashSet<NetworkBehaviour> Pads = new HashSet<NetworkBehaviour>();

        internal static bool Patched { get; private set; }

        internal static bool Ready => Patched && Link.Ready;

        internal static IReadOnlyCollection<NetworkBehaviour> LivePads => Pads;

        public static void TryPatch(Harmony harmony)
        {
            if (!Link.Ready) return;
            try
            {
                var type = Link.TypeOf(ModSpecs.LethalThingsType) ?? throw new MissingMemberException(ModSpecs.LethalThingsType);
                var trigger = Link.Member(ModSpecs.LethalThingsType, "OnTriggerStay") as MethodInfo ?? throw new MissingMethodException("OnTriggerStay");
                var move = Link.Member(ModSpecs.LethalThingsType, "TeleportEnemy") as MethodInfo ?? throw new MissingMethodException("TeleportEnemy");
                var spawn = Link.Member(ModSpecs.LethalThingsType, "OnNetworkSpawn") as MethodInfo ?? throw new MissingMethodException("OnNetworkSpawn");
                var despawn = Link.Member(ModSpecs.LethalThingsType, "OnNetworkDespawn") as MethodInfo ?? throw new MissingMethodException("OnNetworkDespawn");
                const BindingFlags flags = BindingFlags.Static | BindingFlags.NonPublic;
                harmony.Patch(trigger, prefix: new HarmonyMethod(typeof(LethalThingsTeleporter).GetMethod(nameof(TriggerPrefix), flags)));
                harmony.Patch(move, prefix: new HarmonyMethod(typeof(LethalThingsTeleporter).GetMethod(nameof(MovePrefix), flags)), postfix: new HarmonyMethod(typeof(LethalThingsTeleporter).GetMethod(nameof(MovePostfix), flags)));
                harmony.Patch(spawn, postfix: new HarmonyMethod(typeof(LethalThingsTeleporter).GetMethod(nameof(SpawnPostfix), flags)));
                harmony.Patch(despawn, postfix: new HarmonyMethod(typeof(LethalThingsTeleporter).GetMethod(nameof(DespawnPostfix), flags)));
                Patched = type != null;
            }
            catch (Exception e)
            {
                Patched = false;
                Link.Fail($"hooking the teleporter trap failed ({e.GetType().Name}: {e.Message}). Slimes are not moved by teleporter pads. {Fallback}");
            }
        }

        // False skips the trap's own trigger for this touch: a slime that must not go is never caught.
        private static bool TriggerPrefix(object __instance, Collider __0)
        {
            try
            {
                if (!(__instance is NetworkBehaviour pad) || !pad.IsServer || __0 == null) return true;
                var detect = __0.GetComponent<EnemyAICollisionDetect>();
                if (!(detect != null && detect.mainScript is BusinessGooAI goo)) return true;
                if (!goo.PadAllows(out var why))
                {
                    ModLog.DebugEvery($"Teleporter pad skips a slime ({goo.Kind}): {why}.");
                    return false;
                }
                ModLog.DebugEvery($"Teleporter pad sees a slime ({goo.Kind}) on it.");
                return true;
            }
            catch (Exception faultEx)
            {
                ModFault.Report("LethalThingsTeleporter.TriggerPrefix", faultEx);
                return true;
            }
        }

        // The trap moved a creature. A slime is moved again by its own host move, which every peer plays.
        private static void MovePrefix(EnemyAI __0, out Vector3 __state)
        {
            // The trap writes the position in this call. Keep where the slime stood.
            __state = __0 != null ? __0.transform.position : Vector3.zero;
        }

        private static void MovePostfix(EnemyAI __0, Vector3 __1, Vector3 __state)
        {
            try
            {
                if (__0 is BusinessGooAI goo && goo.IsServer) goo.PadMoved(__1, __state);
            }
            catch (Exception faultEx)
            {
                ModFault.Report("LethalThingsTeleporter.MovePostfix", faultEx);
            }
        }

        private static void SpawnPostfix(object __instance)
        {
            if (__instance is NetworkBehaviour pad) Pads.Add(pad);
        }

        private static void DespawnPostfix(object __instance)
        {
            if (__instance is NetworkBehaviour pad) Pads.Remove(pad);
        }

        private static FieldInfo? Field(string name) => Link.Member(ModSpecs.LethalThingsType, name) as FieldInfo;

        /// <summary>Seconds of the pad's cooldown left. Host value.</summary>
        internal static float CooldownLeft(NetworkBehaviour pad)
        {
            try
            {
                return (Field("teleportCooldown")?.GetValue(pad) as NetworkVariable<float>)?.Value ?? float.MaxValue;
            }
            catch (Exception e)
            {
                Link.Fail($"reading the pad cooldown failed ({e.GetType().Name}: {e.Message}). {Fallback}");
                Patched = false;
                return float.MaxValue;
            }
        }

        /// <summary>Seconds between the touch and the move.</summary>
        internal static float ChargeUp(NetworkBehaviour pad)
        {
            try
            {
                return Field("teleporterChargeUp")?.GetValue(pad) is float f ? f : 2f;
            }
            catch (Exception e)
            {
                Link.Fail($"reading the pad charge-up failed ({e.GetType().Name}: {e.Message}). {Fallback}");
                Patched = false;
                return 2f;
            }
        }

        /// <summary>Host only. The trap's own prime: sets the cooldown and plays the prime sound on every peer.</summary>
        internal static bool Prime(NetworkBehaviour pad)
        {
            try
            {
                var m = Link.Member(ModSpecs.LethalThingsType, "PlayPrimeServerRpc") as MethodInfo;
                if (m == null) return false;
                m.Invoke(pad, null);
                return true;
            }
            catch (Exception e)
            {
                Link.Fail($"priming the pad failed ({e.GetType().Name}: {e.Message}). {Fallback}");
                Patched = false;
                return false;
            }
        }

        /// <summary>Every peer. Plays the trap's beam-up sound at the pad.</summary>
        internal static void PlayBeamUp(NetworkBehaviour pad)
        {
            try
            {
                var audio = Field("teleporterAudio")?.GetValue(pad) as AudioSource;
                var clip = Field("teleporterBeamUpSFX")?.GetValue(pad) as AudioClip;
                if (audio != null && clip != null) audio.PlayOneShot(clip);
            }
            catch (Exception e)
            {
                Link.Fail($"playing the pad sound failed ({e.GetType().Name}: {e.Message}). {Fallback}");
                Patched = false;
            }
        }
    }
}

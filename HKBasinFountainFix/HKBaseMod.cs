using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using HutongGames.PlayMaker;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography.X509Certificates;
using UnityEngine;

[BepInPlugin("com.priler.hkbasinfountainfix", "HK Basin Fountain Fix", "1.0.0")]
public class HKMod : BaseUnityPlugin
{
    internal new static ManualLogSource Logger;
    public static bool isPartialDonationAccepted = false;

    private void Awake()
    {
        Logger = base.Logger;
        Logger.LogInfo("Plugin loaded and initialized.");

        Harmony.CreateAndPatchAll(typeof(HKMod), null);
    }

    [HarmonyPostfix]
    [HarmonyPatch(typeof(PlayMakerFSM), "OnEnable")]
    // Postfix runs after FSM has finished its own OnEnable setup
    static void OnEnable(PlayMakerFSM __instance)
    {
        if (__instance.gameObject.name.Contains("Fountain Donation") && __instance.FsmName == "Conversation Control")
        {

            //FsmEvent fullDonationFsmEvent;
            //var states = __instance.Fsm.States;
            //for (int i = 0; i < states.Length; i++)
            //{
            //    Logger.LogInfo($"State: {states[i]?.Name}");
            //    //if (states[i]?.Name == "Full Donation")
            //    //    fullDonationFsmEvent = states[i];
            //}

            InsertFsmState(__instance, "Partial Donate", new AcceptPartialDonation(__instance));
            InsertFsmState(__instance, "Full Donation", new TakeAllGeo(__instance));
        }
    }

    private static void InsertFsmState(PlayMakerFSM fsm, string stateName, FsmStateAction actionToInsert)
    {
        var state = GetStateByName(fsm, stateName);
        if (state == null)
        {
            Logger.LogInfo($"'{stateName}' state not found.");
            return;
        }

        // Avoid injecting multiple times
        if (state.Actions != null && state.Actions.Any(a => a.GetType() == actionToInsert.GetType()))
        {
            return;
        }

        // Insert our action at index 0 (first to run)
        var actions = (state.Actions != null)
            ? state.Actions.ToList()
            : new List<FsmStateAction>();

        actions.Insert(0, actionToInsert);
        state.Actions = actions.ToArray();
        
        Logger.LogInfo($"Injected {actionToInsert.GetType().Name} into '{stateName}'.");
    }

    private static FsmState GetStateByName(PlayMakerFSM fsm, string stateName)
    {
        if (fsm == null || fsm.Fsm == null) return null;
        // Fast path: FsmStates is usually small
        var states = fsm.Fsm.States;
        if (states == null) return null;
        for (int i = 0; i < states.Length; i++)
        {
            if (states[i]?.Name == stateName)
                return states[i];
        }
        return null;
    }

    public class AcceptPartialDonation : FsmStateAction
    {
        private PlayMakerFSM self;
        public AcceptPartialDonation(PlayMakerFSM self)
        {
            this.self = self;
        }
        public override void OnEnter()
        {
            // Donate all the geo (acept even if not enough)
            Logger.LogInfo($"'Partial Donation: Accept this as full donation.");
            isPartialDonationAccepted = true;
            PlayerData.instance.geoPool = 0; // take the Shade's geo as well

            self.SetState("Full Donation");
        }
    }

    public class TakeAllGeo : FsmStateAction
    {
        private PlayMakerFSM self;
        public TakeAllGeo(PlayMakerFSM self)
        {
            this.self = self;
        }
        public override void OnEnter()
        {
            // Take ALL geo
            if (isPartialDonationAccepted)
            {
                isPartialDonationAccepted = false;
                self.FsmVariables.GetFsmInt("Amount to Donate").Value = 0; // no double charge (partial already took all xD)
                return;
            }

            Logger.LogInfo($"'Full Donation: Taking ALL the geo.");

            var val = self.FsmVariables.GetFsmInt("Amount to Donate").Value;
            PlayerData.instance.geoPool = 0; // take the Shade's geo as well
            self.FsmVariables.GetFsmInt("Amount to Donate").Value = PlayerData.instance.geo;
        }
    }
}
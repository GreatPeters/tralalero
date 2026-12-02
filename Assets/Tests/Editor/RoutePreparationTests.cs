#if UNITY_EDITOR
using System.Linq;
using IndianOceanAssets.ShooterSurvival;
using IndianOceanAssets.ShooterSurvival.Account;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class RoutePreparationTests
{
    const string ScenePath="Assets/ShooterSurvival/Scenes/Tools/Noryangjin_MapTool_Mode_SR18_Revamp.unity";
    [TestCase(.02f)]
    [TestCase(.01f)]
    public void ScopedCombatTurnsAndOnlyOneActiveSecond(float activeStep)
    {
        var scene=EditorSceneManager.OpenPreviewScene(ScenePath);
        try
        {
            var turns=scene.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<NoryangjinTurnSpot>(true)).ToArray();
            var combat=turns.Where(x=>x.CombatCornerActivation).ToArray();
            Assert.That(combat.Length,Is.EqualTo(3));
            CollectionAssert.AreEquivalent(new[]{"Turn_04","Turn_05","Turn_06"},combat.Select(x=>x.name.Substring(x.name.IndexOf("Turn"),7)));
            var state=new RoutePreparation();
            foreach(var source in combat)
            {
                var f=Vector3.ProjectOnPlane(source.TargetWorldDirection,Vector3.up).normalized;
                var activation=source.CombatCornerActivation.position;
                state.Reset();
                state.CompleteTurn(source,90);
                state.EvaluateApproach(activation-f*4);
                Assert.That(state.Remaining,Is.Zero);
                state.EvaluateApproach(activation-f*.5f);
                Assert.That(state.Multiplier(activeStep),Is.EqualTo(1f - .55f * activeStep / .2f).Within(.0001f));
                float activeDistance = 0f;
                for(int i=0;i<Mathf.RoundToInt(1f/activeStep);i++)
                {
                    if(i == Mathf.RoundToInt(.5f/activeStep))
                    {
                        float pausedMultiplier=state.Multiplier(activeStep);
                        state.Elapse(0f);
                        Assert.That(state.Remaining,Is.EqualTo(.5f).Within(.0001f));
                        Assert.That(state.Multiplier(activeStep),Is.EqualTo(pausedMultiplier));
                    }
                    activeDistance += state.Multiplier(activeStep) * activeStep;
                    state.Elapse(activeStep);
                }
                Assert.That(activeDistance,Is.EqualTo(.6975f).Within(.0001f));
                state.EvaluateApproach(activation-f*.5f);
                Assert.That(state.Multiplier(activeStep),Is.EqualTo(1f).Within(.0001f));
            }
            foreach(var plain in turns.Except(combat))
            {
                state.Reset();
                state.CompleteTurn(plain,90);
                state.EvaluateApproach(plain.transform.position);
                Assert.That(state.Remaining,Is.Zero);
            }
        }
        finally {EditorSceneManager.ClosePreviewScene(scene);}
    }

    [TestCase(0f,.10f,.725f)]
    [TestCase(.10f,.10f,.45f)]
    [TestCase(.15f,.10f,.45859375f)]
    [TestCase(.20f,.80f,.725f)]
    [TestCase(.60f,.01f,.7284375f)]
    [TestCase(.90f,.20f,.9828125f)]
    [TestCase(1f,.10f,1f)]
    public void CurveIntegratesRampHoldAndRecoveryAcrossStepBoundaries(float elapsed,float step,float expected)
    {
        var s=EditorSceneManager.OpenPreviewScene(ScenePath);
        try
        {
            var turn=s.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<NoryangjinTurnSpot>(true))
                .First(t=>t.CombatCornerActivation);
            var state=new RoutePreparation();
            state.CompleteTurn(turn,90f);
            state.EvaluateApproach(turn.CombatCornerActivation.position);
            state.Elapse(elapsed);
            Assert.That(state.Multiplier(step),Is.EqualTo(expected).Within(.0001f));
        }
        finally {EditorSceneManager.ClosePreviewScene(s);}
    }

    sealed class Store:IAccountWalletStore
    {
        public AccountWallet data=new(){coins=40000,gems=17,purchaseLevels=new[]{new AccountPurchaseLevel{key="upgrade_lv_16",level=46}}};
        public AccountWallet Read()=>AccountWallet.Copy(data);
        public void Write(AccountWallet w)=>data=AccountWallet.Copy(w);
    }

    [Test]
    public void FormerPreparationIsNoLongerForSaleOrShownAndOldSaveIsNotChanged()
    {
        int id=UpgradeTables.RoutePreparationUpgradeId;
        var store=new Store();var ledger=new AccountLedger(store,MasterCatalog.Current);
        Assert.That(UpgradeTables.MaxLevel(id),Is.Zero);
        Assert.That(ledger.PurchaseUpgrade(id,46),Is.False);
        Assert.That(ledger.PurchaseUpgrade(id,0),Is.False);
        Assert.That(store.data.PurchasedLevel("upgrade_lv_16"),Is.EqualTo(46));
        Assert.That(store.data.coins,Is.EqualTo(40000));
        Assert.That(store.data.gems,Is.EqualTo(17));
        var s=EditorSceneManager.OpenPreviewScene(ScenePath);
        try
        {
            var canvas=s.GetRootGameObjects().Single(x=>x.name=="Canvas").GetComponent<CanvasScript>();
            Assert.That(canvas.transform.Find("UI/Upgrade2").GetComponentsInChildren<UpgradeUI>(true).Any(x=>x.UpgradeId==id),Is.False);
            var names=typeof(AccountLobbyUI).GetField("DetailNames",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic).GetValue(null) as string[];
            Assert.That(names, Is.Not.Empty);
            Assert.That(names.Any(name => name.Contains("준비")), Is.False, "The retired preparation stat has no lobby row.");
        }
        finally {EditorSceneManager.ClosePreviewScene(s);}
    }
}
#endif

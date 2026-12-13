using System.Collections;
using System.Collections.Generic;
using FluffyUnderware.Curvy;
using ScheduleOne.Quests;
using ScheduleOne.Tools;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-30000)]
public sealed class TutorialStart : MonoBehaviour
{
    readonly HashSet<CurvySpline> refreshed=new HashSet<CurvySpline>();
    CurvySpline[] paths;
    QuestEntry[] objectives;
    float nextReview;
    int lastCount=-1;
    void ReviewObjectives()
    {
        if(Time.unscaledTime<nextReview || Time.timeScale<=0) return;
        nextReview=Time.unscaledTime+1;
        var load=ScheduleOne.Persistence.LoadManager.Instance;
        if(!load || !load.IsGameLoaded || load.IsLoading) return;
        if(objectives==null) objectives=FindObjectsOfType<QuestEntry>(true);
        foreach(var entry in objectives)
        {
            if(!entry || entry.State!=EQuestState.Active) continue;
            // A save can resume after the one-time onStart callback. Only replay
            // the bound conversation switch for this specific stale dialogue.
            if(entry.Title=="Talk to Uncle Nelson outside" && entry.onStart.GetPersistentEventCount()==1 &&
                entry.onStart.GetPersistentMethodName(0)=="SetOverrideContainer" &&
                entry.onStart.GetPersistentTarget(0) is ScheduleOne.Dialogue.DialogueController controller &&
                controller && controller.OverrideContainer && controller.OverrideContainer.name=="UncleNelson_TasksNotDone")
            {
                entry.onStart.Invoke();
                Debug.Log("Restored tutorial conversation "+controller.OverrideContainer);
            }
            if(!entry.AutoComplete) continue;
            if(entry.Title.StartsWith("Respond to your customers",System.StringComparison.Ordinal))
            {
                int count=Contract.Contracts.Count;
                if(count!=lastCount)
                {
                    lastCount=count;
                    entry.SetEntryTitle("Respond to your customers in Messages ("+count+"/3)");
                }
            }
            // Re-evaluate only active entries with satisfied native conditions. The
            // regular quest state machine still owns completion and all callbacks.
            if(entry.AutoCompleteConditions.Evaluate()) ScheduleOne.Quests.StateMachine.ChangeState();
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Register()
    {
        SceneManager.sceneLoaded-=Ready;
        SceneManager.sceneLoaded+=Ready;
    }

    static void Ready(Scene scene, LoadSceneMode mode)
    {
        if(scene.name!="Tutorial") return;
        var host=new GameObject("Tutorial initialization");
        SceneManager.MoveGameObjectToScene(host,scene);
        var setup=host.AddComponent<TutorialStart>();
        setup.paths=FindObjectsOfType<CurvySpline>(true);
        foreach(var timer in FindObjectsOfType<IntervalEvent>(true))
        {
            if(timer.gameObject.scene!=scene || timer.name!="Making the Rounds") continue;
            var original=timer.Event;
            var pending=new UnityEvent();
            pending.AddListener(()=>setup.StartCoroutine(WhenReady(timer,original)));
            timer.Event=pending;
        }
    }

    static IEnumerator WhenReady(IntervalEvent timer,UnityEvent original)
    {
        while(timer && !Quest.GetQuest("Another Day in Paradise")) yield return null;
        if(!timer) yield break;
        timer.Event=original;
        original.Invoke();
    }

    // The tutorial activates the roads after sceneLoaded. Refresh each path once
    // after Start, before the generators' first Update reads its segment cache.
    void Update()
    {
        ReviewObjectives();
        if(refreshed.Count>=paths.Length) return;
        foreach(var spline in paths)
            if(spline && spline.gameObject.scene==gameObject.scene && spline.IsInitialized && refreshed.Add(spline))
            {
                spline.SetDirtyAll();
                spline.Refresh();
                Debug.Log("STORY spline "+spline.name+" points="+spline.ControlPointsList.Count);
            }
    }
}

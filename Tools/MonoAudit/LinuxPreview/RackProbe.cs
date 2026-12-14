using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using ScheduleOne.Storage;
using ScheduleOne.UI;
using ScheduleOne.Interaction;
using ScheduleOne.PlayerScripts;
using TouchPhase=UnityEngine.InputSystem.TouchPhase;

// Editor-only. Read the rack position and UI rectangles, then send only touches.
// No teleportation, inventory mutation, quest setters or interaction method calls.
public static class RackProbe
{
    static Touchscreen screen;
    static WorldTouchPad pad;
    static StorageEntity rack;
    static HotbarSlot original,other;
    static bool moving;
    static Vector3 beforeSwitch;
    static InteractionManager interaction;
    static int age,lastFrame=-1,stage,stageFrame;
    static Vector2 start,end;
    static Collider handle;
    static bool HasTool(ScheduleOne.ItemFramework.ItemSlot s) =>
        s!=null && s.ItemInstance!=null && s.ItemInstance.Definition.ID=="trimmers";
    static void Contact(int id, Vector2 position, TouchPhase phase)
    {
        InputSystem.QueueStateEvent(screen,new TouchState{touchId=id,position=position,phase=phase});
    }
    static void Next(int next) { stage=next;stageFrame=age; }
    static Vector2 Position(ItemSlotUI slot)
    {
        var canvas=slot.GetComponentInParent<Canvas>();
        return RectTransformUtility.WorldToScreenPoint(canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera,slot.Rect.TransformPoint(slot.Rect.rect.center));
    }
    static void CheckConversation()
    {
        foreach(var entry in Object.FindObjectsOfType<ScheduleOne.Quests.QuestEntry>(true))
        {
            if(entry.Title!="Talk to Uncle Nelson outside") continue;
            var ev=entry.onStart;
            var controller=ev.GetPersistentTarget(0) as ScheduleOne.Dialogue.DialogueController;
            if(!controller || ev.GetPersistentMethodName(0)!="SetOverrideContainer")
                throw new System.Exception("Missing Nelson callback");
            // Resolve Unity's serialized callback without executing it or modifying the quest.
            var flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
            var prepare=typeof(UnityEngine.Events.UnityEventBase).GetMethod("PrepareInvoke",flags);
            var calls=(System.Collections.IList)prepare.Invoke(ev,null);
            foreach(object call in calls)
            {
                var arg=call.GetType().GetField("m_Arg1",flags)?.GetValue(call) as ScheduleOne.Dialogue.Conversation;
                if(arg && arg.name=="UncleNelson_Tutorial_Morning")
                {
                    Debug.Log("RACK verified Nelson listener "+arg.name+" initial="+controller.OverrideContainer);
                    return;
                }
            }
            throw new System.Exception("Unity could not bind Nelson's morning conversation");
        }
        throw new System.Exception("Missing Nelson quest");
    }
    public static bool Tick(Camera eye)
    {
        if(!eye || lastFrame==Time.frameCount) return false;
        lastFrame=Time.frameCount;
        if(!pad)
        {
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            NewGameTest.CheckRig();
            CheckConversation();
            screen=InputSystem.AddDevice<Touchscreen>();
            pad=WorldTouchPad.Create();
            interaction=Object.FindObjectOfType<InteractionManager>();
            foreach(var entity in Object.FindObjectsOfType<StorageEntity>())
                foreach(var slot in entity.ItemSlots) if(HasTool(slot)) rack=entity;
            if(!rack || !interaction) throw new System.Exception("Missing trimmer rack or interaction manager");
            foreach(var c in rack.GetComponentsInChildren<Collider>())
            {
                var obj=c.GetComponentInParent<InteractableObject>();
                Debug.Log($"RACK bounds {c.name} {c.bounds} interaction={obj} layer={c.gameObject.layer}");
                if(obj && c.enabled && (!handle || c.bounds.size.y>handle.bounds.size.y)) handle=c;
            }
            Debug.Log("RACK target "+rack.name+" "+rack.transform.position);
        }
        age++;
        int elapsed=age-stageFrame;
        if(age>300) throw new System.Exception("Touch interaction timeout at stage "+stage);
        if(age<8) return false;
        var origin=eye.transform.position;
        var target=handle?handle.bounds.center:rack.transform.position+Vector3.up*.92f;
        if(Vector3.Distance(origin,target)<2f)
        {
            target.y+=.32f-.26f*((age/16)%5);
            if(age%24==0)
            {
                Debug.Log($"RACK blocked={interaction.IsAnythingBlockingInteraction()} rig={PlayerCamera.Instance.transform.position} forward={PlayerCamera.Instance.transform.forward}");
                foreach(var h in Physics.RaycastAll(origin,eye.transform.forward,2f,~0,QueryTriggerInteraction.Collide))
                    Debug.Log($"RACK hit {h.collider.name} at {h.distance} layer={h.collider.gameObject.layer}");
            }
        }
        var local=eye.transform.InverseTransformPoint(target);
        var hover=interaction.HoveredInteractableObject;
        var ui=Object.FindObjectOfType<StorageMenu>(true);
        if(age%12==0) Debug.Log($"RACK stage={stage} eye={origin} relative={local} hover={hover} open={(ui && ui.IsOpen)}");
        if(stage==0)
        {
            if(hover && (hover.transform.IsChildOf(rack.transform) || rack.transform.IsChildOf(hover.transform)))
            {
                Contact(6,pad.InteractionCenter,TouchPhase.Began);
                Next(3);
            }
            else if(Mathf.Abs(local.x)>Mathf.Max(.22f,local.z*.08f) || Mathf.Abs(local.y)>.12f || local.z<0)
            {
                float yaw=Mathf.Atan2(local.x,local.z);
                float pitch=Mathf.Atan2(local.y,new Vector2(local.x,local.z).magnitude);
                start=pad.LookCenter;
                end=start+Vector2.ClampMagnitude(new Vector2(yaw,pitch)*.29f,.22f)*pad.Radius;
                Contact(7,start,TouchPhase.Began);
                Next(1);
            }
            else if(local.z>1.45f)
            {
                Contact(5,pad.MoveCenter,TouchPhase.Began);
                Next(2);
            }
        }
        else if(stage==1)
        {
            if(elapsed==1) Contact(7,end,TouchPhase.Moved);
            if(elapsed==2) Contact(7,end,TouchPhase.Ended);
            if(elapsed>=5) Next(0);
        }
        else if(stage==2)
        {
            if(elapsed==1)
            {
                var step=Vector2.up;
                // Stay in the aisle until the shelf is within reach.
                if(local.z>2.6f) step=new Vector2(.31f,1);
                Contact(5,pad.MoveCenter+step*pad.Radius*.5f,TouchPhase.Moved);
            }
            if(elapsed==3) Contact(5,pad.MoveCenter,TouchPhase.Ended);
            if(elapsed>=7) Next(0);
        }
        else if(stage==3)
        {
            if(elapsed==4) Contact(6,pad.InteractionCenter,TouchPhase.Ended);
            if(elapsed>15 && ui && ui.IsOpen)
            {
                var inv=Object.FindObjectOfType<PlayerInventory>();
                ItemSlotUI from=null,to=null;
                foreach(var slot in ui.SlotsUIs) if(slot && HasTool(slot.assignedSlot)) from=slot;
                foreach(var slot in inv.SlotUIs) if(slot && slot.assignedSlot is HotbarSlot targetSlot && !targetSlot.IsSelected && targetSlot.ItemInstance==null) {to=slot;break;}
                if(!from || !to) throw new System.Exception("Rack opened but no matching slot");
                start=Position(from);
                end=Position(to);
                Debug.Log($"RACK drag {start} to {end}");
                Contact(8,start,TouchPhase.Began);
                Next(4);
            }
            else if(elapsed>32) Next(0);
        }
        else if(stage==4)
        {
            if(elapsed<=21)
            {
                var m=Object.FindObjectOfType<ScheduleOne.UI.Items.ItemUIManager>();
                Debug.Log($"RACK trace {elapsed} position={ScheduleOne.GameInput.MousePosition} click={ScheduleOne.GameInput.GetButton(0)} down={ScheduleOne.GameInput.GetButtonDown(0)} allow={m.DraggingEnabled} slot={m.HoveredSlot} drag={m.IsCurrentlyDragging}");
            }
            if(elapsed==6 || elapsed==14) Debug.Log($"RACK pointer down={ScheduleOne.GameInput.DevicePointerDown} position={ScheduleOne.GameInput.GetPointerPosition()} pad={ScheduleOne.GameInput.GetCurrentInputDeviceIsGamepad()}");
            if(elapsed<=14) Contact(8,Vector2.Lerp(start,end,elapsed/14f),TouchPhase.Moved);
            if(elapsed==16) Contact(8,end,TouchPhase.Ended);
            if(elapsed>=28)
            {
                foreach(var slot in Object.FindObjectOfType<PlayerInventory>().hotbarSlots)
                    if(HasTool(slot))
                    {
                        Debug.Log("RACK drag verified");
                        start=new Vector2(Screen.width*.5f,Screen.height-8);
                        Contact(10,start,TouchPhase.Began);
                        Next(5);return false;
                    }
                throw new System.Exception("Trimmers did not arrive in the hotbar");
            }
        }
        else if(stage==5)
        {
            if(elapsed==3) Contact(10,start,TouchPhase.Ended);
            if(elapsed>14 && (!ui || !ui.IsOpen))
            {
                foreach(var slot in Object.FindObjectOfType<PlayerInventory>().SlotUIs)
                    if(slot && HasTool(slot.assignedSlot))
                    {
                        var held=(HotbarSlot)slot.assignedSlot;
                        Debug.Log("RACK before tap selected="+held.IsSelected+" slot="+Position(slot));
                        original=held;
                        end=Position(slot);
                        Contact(11,end,TouchPhase.Began);
                        Next(held.IsSelected?8:6);return false;
                    }
            }
        }
        else if(stage==8)
        {
            if(elapsed==3) Contact(11,end,TouchPhase.Ended);
            if(elapsed>12)
            {
                if(original.IsSelected) throw new System.Exception("Number tap did not holster the auto-equipped trimmers");
                Debug.Log("RACK holster verified");
                Contact(11,end,TouchPhase.Began);
                Next(6);return false;
            }
        }
        else if(stage==6)
        {
            if(elapsed==2 || elapsed==5)
                Debug.Log("RACK after tap number="+ScheduleOne.GameInput.DeviceNumber+" equipped="+Object.FindObjectOfType<PlayerInventory>().EquippedSlotIndex);
            if(elapsed==3) Contact(11,end,TouchPhase.Ended);
            if(elapsed>18)
            {
                var inv=Object.FindObjectOfType<PlayerInventory>();
                if(!HasTool(inv.equippedSlot)) throw new System.Exception("Direct hotbar tap did not equip the trimmers");
                Debug.Log("RACK hotbar tap verified");
                original=inv.equippedSlot;
                foreach(var uiSlot in inv.SlotUIs)
                {
                    if(!uiSlot || !(uiSlot.assignedSlot is HotbarSlot slot) || slot==original) continue;
                    other=slot;
                    end=Position(uiSlot);
                    beforeSwitch=eye.transform.position;
                    Contact(12,pad.MoveCenter,TouchPhase.Began);
                    Next(7);return false;
                }
                throw new System.Exception("No second hotbar slot");
            }
        }
        else if(stage==7)
        {
            if(elapsed<12) Contact(12,pad.MoveCenter+Vector2.up*pad.Radius*.6f,TouchPhase.Moved);
            if(elapsed==4) Contact(13,end,TouchPhase.Began);
            if(elapsed==7) Contact(13,end,TouchPhase.Ended);
            if(elapsed>=4 && elapsed<=14)
                Debug.Log($"RACK switch {elapsed} stick={pad.MoveInput} first={original.IsSelected} second={other.IsSelected} index={Object.FindObjectOfType<PlayerInventory>().EquippedSlotIndex}");
            if(elapsed>=4 && elapsed<=14 && pad.MoveInput.y>.25f && other.IsSelected)
                moving=true;
            if(elapsed==12) Contact(12,pad.MoveCenter,TouchPhase.Ended);
            if(elapsed>15)
            {
                float travel=Vector3.ProjectOnPlane(eye.transform.position-beforeSwitch,Vector3.up).magnitude;
                Debug.Log($"RACK travel during switch {travel:F3}");
                if(!moving || travel<.03f || original.IsSelected || !other.IsSelected)
                    throw new System.Exception("Moving hotbar change failed");
                Debug.Log("RACK moving switch deselected trimmers");
                return true;
            }
        }
        return false;
    }
}

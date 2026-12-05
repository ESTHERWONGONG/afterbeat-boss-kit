using Afterbeat.BossKit;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Afterbeat.BossKit.Editor
{
    public static class AfterbeatBossSetup
    {
        const string ControllerPath="Assets/AfterbeatBossKit/Humanoid/AfterbeatHumanoid.controller";
        static void UseClips(Animator model){
            Undo.RecordObject(model,"Use AFTERBEAT Humanoid animations");
            model.runtimeAnimatorController=AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
            model.applyRootMotion=false;
            EditorUtility.SetDirty(model);PrefabUtility.RecordPrefabInstancePropertyModifications(model);
        }
        [MenuItem("Tools/AFTERBEAT/Use bundled Humanoid motions on selected Boss")]
        static void UseSelected(){
            var selected=Selection.activeGameObject;
            var model=selected?selected.GetComponentInChildren<Animator>(true):null;
            if(!model||!model.avatar||!model.avatar.isValid||!model.avatar.isHuman){
                EditorUtility.DisplayDialog("AFTERBEAT","请选中含有效 Humanoid Avatar 的场景角色。","好");return;
            }
            UseClips(model);EditorSceneManager.MarkSceneDirty(selected.scene);
        }

        [MenuItem("Tools/AFTERBEAT/Bind selected Boss")]
        public static void Bind(){
            GameObject actor=Selection.activeGameObject;
            if(!actor || EditorUtility.IsPersistent(actor)){
                EditorUtility.DisplayDialog("AFTERBEAT","请在 Hierarchy 选中新 Boss 的角色根节点。","好");return;
            }
            var body=actor.GetComponent<CharacterController>();
            if(!body){
                body=Undo.AddComponent<CharacterController>(actor);
                body.center=Vector3.up;body.height=2;body.radius=.45f;
            }
            var boss=actor.GetComponent<AfterbeatBoss>()??Undo.AddComponent<AfterbeatBoss>(actor);
            Undo.RecordObject(boss,"Bind AFTERBEAT Boss");
            boss.model=boss.model?boss.model:actor.GetComponentInChildren<Animator>(true);
            if(boss.model && boss.model.avatar && boss.model.avatar.isHuman && !boss.model.runtimeAnimatorController)UseClips(boss.model);
            if(!boss.presentationPivot && boss.model && boss.model.transform!=actor.transform)boss.presentationPivot=boss.model.transform;
            var player=GameObject.FindGameObjectWithTag("Player");
            if(!boss.target&&player)boss.target=player.transform;
            if(!boss.battleCamera)boss.battleCamera=Camera.main;
            if(boss.battleCamera){
                var camera=boss.battleCamera.GetComponent<AfterbeatBossCamera>()??Undo.AddComponent<AfterbeatBossCamera>(boss.battleCamera.gameObject);
                Undo.RecordObject(camera,"Bind boss camera");camera.boss=boss;
                EditorUtility.SetDirty(camera);PrefabUtility.RecordPrefabInstancePropertyModifications(camera);
                EditorSceneManager.MarkSceneDirty(camera.gameObject.scene);
            }
            EditorUtility.SetDirty(boss);PrefabUtility.RecordPrefabInstancePropertyModifications(boss);
            EditorSceneManager.MarkSceneDirty(actor.scene);Selection.activeObject=boss;
            Debug.Log("AFTERBEAT 已挂载。检查 Target、Battle Camera、Floors 和 Obstacles。Play 中可在组件菜单单独测试砸地。",boss);
        }
    }
}

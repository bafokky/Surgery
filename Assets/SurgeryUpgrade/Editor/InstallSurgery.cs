using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace SurgeryUpgrade.Editor
{
    public static class InstallSurgery
    {
        const string Pre="Assets/Scenes/Loc1_PreOp.unity";
        const string Op="Assets/Scenes/Loc2_OperatingRoom.unity";
        const string Simulator="Assets/Samples/XR Interaction Toolkit/3.4.1/XR Device Simulator/XR Device Simulator.prefab";
        const string Patient1="Assets/Prefabs/PatientData/Patient_01.asset";
        const string Patient2="Assets/Prefabs/PatientData/Patient_02.asset";
        static T[] Find<T>() where T:UnityEngine.Object => Object.FindObjectsByType<T>(FindObjectsInactive.Include,FindObjectsSortMode.None);
        static GameObject Named(string name)=>Find<Transform>().FirstOrDefault(t=>t.name==name)?.gameObject;
        static T GetOrAdd<T>(GameObject go) where T:Component => go.GetComponent<T>() ?? go.AddComponent<T>();
        static GameObject Root(string name)=>Named(name)??new GameObject(name);

        [MenuItem("Surgery Upgrade/1. Install both scenes")]
        public static void Install()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode){EditorUtility.DisplayDialog("Surgery","Stop Play Mode before installing.","OK");return;}
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            if(!EditorUtility.DisplayDialog("Surgery Upgrade","Update the two Surgery scenes and patient quiz answers? Commit or copy the project first. VR mode is the default.","Install","Cancel"))return;
            if(AssetDatabase.LoadAssetAtPath<SceneAsset>(Pre)==null||AssetDatabase.LoadAssetAtPath<SceneAsset>(Op)==null){Debug.LogError("Surgery Upgrade: scenes not found.");return;}
            var p1=AssetDatabase.LoadAssetAtPath<PatientData>(Patient1);
            var p2=AssetDatabase.LoadAssetAtPath<PatientData>(Patient2);
            // Correct the original four misconfigured answers only if the question count matches.
            if(p1!=null&&p1.quizQuestions.Count==2){p1.quizQuestions[0].correctIndex=1;p1.quizQuestions[1].correctIndex=0;EditorUtility.SetDirty(p1);}
            if(p2!=null&&p2.quizQuestions.Count==2){p2.quizQuestions[0].correctIndex=0;p2.quizQuestions[1].correctIndex=0;EditorUtility.SetDirty(p2);}
            var font=AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
            var list=EditorBuildSettings.scenes.Where(s=>s.path!=Pre&&s.path!=Op&&s.path!="Assets/Scenes/SampleScene.unity").ToList();
            list.Insert(0,new EditorBuildSettingsScene(Pre,true));list.Insert(1,new EditorBuildSettingsScene(Op,true));EditorBuildSettings.scenes=list.ToArray();

            var pre=EditorSceneManager.OpenScene(Pre,OpenSceneMode.Single);
            var flow=GetOrAdd<PreOpFlow>(Root("Surgery Upgrade | PreOp"));
            var loader=Find<DoorSceneLoader>().FirstOrDefault(x=>x.sceneToLoad=="Loc2_OperatingRoom");
            flow.door=loader!=null?loader.GetComponent<XRSimpleInteractable>():null;
            flow.socket=Named("CardSocket")?.GetComponent<XRSocketInteractor>();
            flow.boardHeader=Named("SelectedPatientHeader")?.GetComponent<TMP_Text>();
            flow.boardBody=Named("ProtocolStepsText")?.GetComponent<TMP_Text>();
            flow.protocolPanel=Named("Image");
            flow.uiFont=font;
            if(flow.door==null||flow.socket==null||flow.boardHeader==null||flow.boardBody==null)
                Debug.LogError("Surgery Upgrade: check PreOp references in Inspector.");
            // Preserve the original board and its assignments.
            var board=Find<MagneticBoardController>().FirstOrDefault();
            if(board!=null){var so=new SerializedObject(board);var v=so.FindProperty("protocolPanel");if(v!=null)flow.protocolPanel=v.objectReferenceValue as GameObject;}
            // Disable any prior direct transition in edit mode as well.
            if(flow.door!=null)for(int i=0;i<flow.door.selectEntered.GetPersistentEventCount();i++)
                if(flow.door.selectEntered.GetPersistentMethodName(i)=="LoadScene")
                    flow.door.selectEntered.SetPersistentListenerState(i,UnityEngine.Events.UnityEventCallState.Off);
            // Existing XR UI works through the tracked-device raycaster; add to world canvases used by the board.
            foreach(var canvas in Find<Canvas>())if(canvas.renderMode==RenderMode.WorldSpace)
                GetOrAdd<TrackedDeviceGraphicRaycaster>(canvas.gameObject);
            flow.EnsureSceneLayout(LayoutMaterial);
            SetSimulator(false);
            EditorUtility.SetDirty(flow);EditorSceneManager.MarkSceneDirty(pre);EditorSceneManager.SaveScene(pre);

            var op=EditorSceneManager.OpenScene(Op,OpenSceneMode.Single);
            var game=GetOrAdd<OperationFlow>(Root("Surgery Upgrade | Operation"));
            game.bed=Named("surgica_table")?.transform;
            if(game.bed==null)game.bed=Named("surgical_bed")?.transform;
            game.uiFont=font;game.editorPreviewPatient=p1;
            game.EnsureSceneLayout(LayoutMaterial);
            SetSimulator(false);
            EditorUtility.SetDirty(game);EditorSceneManager.MarkSceneDirty(op);EditorSceneManager.SaveScene(op);
            AssetDatabase.SaveAssets();
            EditorSceneManager.OpenScene(Pre,OpenSceneMode.Single);
            Debug.Log("Surgery Upgrade installed. Start Play Mode in Loc1_PreOp. VR hardware mode is selected.");
        }
        static void SetSimulator(bool enabled)
        {
            var obj=Named("XR Device Simulator");
            if(obj==null){var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Simulator);if(prefab!=null)obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab);}
            if(obj==null){Debug.LogWarning("XR Device Simulator prefab not found.");return;}
            obj.SetActive(enabled);EditorUtility.SetDirty(obj);EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }
        static void SwitchMode(bool simulator)
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode)return;
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var current=SceneManager.GetActiveScene().path;
            foreach(var p in new[]{Pre,Op}){var scene=EditorSceneManager.OpenScene(p,OpenSceneMode.Single);SetSimulator(simulator);EditorSceneManager.SaveScene(scene);}
            if(!string.IsNullOrEmpty(current))EditorSceneManager.OpenScene(current,OpenSceneMode.Single);
            Debug.Log(simulator?"Surgery: desktop simulator enabled in both scenes.":"Surgery: simulator disabled in both scenes for physical VR controllers.");
        }
        [MenuItem("Surgery Upgrade/2. VR headset and controllers")] public static void VR()=>SwitchMode(false);
        [MenuItem("Surgery Upgrade/3. Laptop simulator")] public static void Laptop()=>SwitchMode(true);

        private static Material LayoutMaterial(Color color)
        {
            const string parent = "Assets/SurgeryUpgrade";
            const string folder = "Scene Materials";
            string directory = $"{parent}/{folder}";
            if (!AssetDatabase.IsValidFolder(directory)) AssetDatabase.CreateFolder(parent, folder);
            string path = $"{directory}/{ColorUtility.ToHtmlStringRGB(color)}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;

            material = WorldUI.CreateLayoutMaterial(color);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        [MenuItem("Surgery Upgrade/4. Make scene objects editable")]
        public static void MakeSceneObjectsEditable()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            BakeScene<PreOpFlow>(Pre, flow => flow.EnsureSceneLayout(LayoutMaterial));
            BakeScene<OperationFlow>(Op, flow => flow.EnsureSceneLayout(LayoutMaterial));
            AssetDatabase.SaveAssets();
        }

        private static void BakeScene<T>(string path, System.Action<T> bake) where T : Component
        {
            var previous = SceneManager.GetActiveScene();
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var flow = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).Single();
                bake(flow);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene))
                    throw new System.InvalidOperationException($"Could not save {path}.");
            }
            finally
            {
                if (previous.isLoaded) SceneManager.SetActiveScene(previous);
                if (opened && !scene.isDirty) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}

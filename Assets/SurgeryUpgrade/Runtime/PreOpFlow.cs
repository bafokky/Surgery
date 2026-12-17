using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Filtering;

namespace SurgeryUpgrade
{
    public static class FlowState
    {
        public static PatientData Patient;
        public static bool Washed;
        public static string Result;
        public static readonly HashSet<PatientData> CuredPatients = new();

        public static void MarkCured(PatientData patient)
        {
            if (patient != null) CuredPatients.Add(patient);
        }

        public static bool IsCured(PatientData patient) => patient != null && CuredPatients.Contains(patient);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Patient = null; Washed = false; Result = null; CuredPatients.Clear(); }
    }

    public static class WorldUI
    {
        public static readonly Color Ink = new Color(.86f,.95f,.97f);
        public static readonly Color Navy = new Color(.035f,.09f,.12f,.97f);
        public static readonly Color Teal = new Color(.08f,.48f,.48f);
        public static Canvas Panel(string name, Transform parent, Vector3 pos, Quaternion rot, float width, float height, TMP_FontAsset font)
        {
            var g = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(TrackedDeviceGraphicRaycaster));
            g.transform.SetParent(parent, false);
            g.transform.SetPositionAndRotation(pos,rot);
            g.transform.localScale = Vector3.one * .001f;
            var c = g.GetComponent<Canvas>(); c.renderMode = RenderMode.WorldSpace; c.worldCamera = FindSceneCamera(g.scene);
            g.GetComponent<RectTransform>().sizeDelta = new Vector2(width,height);
            var bg = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(g.transform,false);
            var r = bg.GetComponent<RectTransform>(); r.anchorMin=Vector2.zero; r.anchorMax=Vector2.one; r.offsetMin=Vector2.zero; r.offsetMax=Vector2.zero;
            bg.GetComponent<Image>().color=Navy; bg.GetComponent<Image>().raycastTarget=false;
            return c;
        }
        public static TMP_Text Text(Transform parent, string name, string content, Vector2 position, Vector2 size, float fontSize, TMP_FontAsset font)
        {
            var g = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            g.transform.SetParent(parent,false); var t=g.GetComponent<TextMeshProUGUI>(); 
            t.rectTransform.anchoredPosition=position; t.rectTransform.sizeDelta=size; 
            if(font!=null)t.font=font; t.fontSize=fontSize; t.text=content; t.color=Ink; t.raycastTarget=false;
            t.alignment=TextAlignmentOptions.MidlineLeft; t.textWrappingMode=TextWrappingModes.Normal; return t;
        }
        public static Button Button(Transform parent,string label,Vector2 pos,Vector2 size,TMP_FontAsset font,out TMP_Text text)
        {
            var g=new GameObject(label,typeof(RectTransform),typeof(Image),typeof(Button));
            g.transform.SetParent(parent,false); var r=g.GetComponent<RectTransform>(); r.anchoredPosition=pos;r.sizeDelta=size;
            var image=g.GetComponent<Image>(); image.color=Teal;
            var b=g.GetComponent<Button>(); b.transition=Selectable.Transition.None; b.targetGraphic=image;
            text=Text(g.transform,"Label",label,Vector2.zero,size-new Vector2(26,12),25,font);
            text.alignment=TextAlignmentOptions.Center; return b;
        }
        public static TMP_FontAsset FindFont()
        {
            var all=Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            foreach(var t in all) if(t.font!=null && t.font.HasCharacter('Я')) return t.font;
            return TMP_Settings.defaultFontAsset;
        }
        public static Camera FindSceneCamera(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
                foreach (var camera in root.GetComponentsInChildren<Camera>())
                    if (camera.CompareTag("MainCamera")) return camera;
            return null;
        }

        public static Material CreateLayoutMaterial(Color color)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            return new Material(shader) { color = color };
        }
        public static Quaternion Face(Camera camera) => Quaternion.LookRotation(Vector3.ProjectOnPlane(camera.transform.forward,Vector3.up).normalized,Vector3.up);
    }

    public class PreOpFlow : MonoBehaviour
    {
        public XRSimpleInteractable door;
        public TMP_Text boardHeader, boardBody;
        public GameObject protocolPanel;
        public XRSocketInteractor socket;
        public TMP_FontAsset uiFont;
        public Vector3 washStationPosition = new Vector3(-10.2f,.85f,22.1f);
        [SerializeField] private Transform quizAnchor;
        [SerializeField] private Canvas panel;
        [SerializeField] private TMP_Text title, question, washLabel;
        [SerializeField] private Button closeButton;
        [SerializeField] private List<Button> buttons=new();
        [SerializeField] private List<TMP_Text> labels=new();
        [SerializeField] private XRSimpleInteractable washButton;
        private PatientData patient;
        private int index,score,required;
        private bool busy;
        private Coroutine routine;

        IEnumerator Start()
        {
            EnsureSceneLayout();
            washButton.selectEntered.AddListener(_=>{FlowState.Washed=true;washLabel.text="Руки обработаны";});
            closeButton.onClick.AddListener(Close);
            for (int i = 0; i < buttons.Count; i++)
            {
                int choice = i;
                buttons[i].onClick.AddListener(() => Answer(choice));
            }
            panel.gameObject.SetActive(false);
            if(door!=null) {
                for(int i=0;i<door.selectEntered.GetPersistentEventCount();i++)
                    if(door.selectEntered.GetPersistentMethodName(i)=="LoadScene")
                        door.selectEntered.SetPersistentListenerState(i,UnityEngine.Events.UnityEventCallState.Off);
                door.selectEntered.AddListener(_=>OpenQuiz());
            }
            if(socket!=null) socket.selectFilters.Add(new XRSelectFilterDelegate((_, item)=>item.transform.GetComponentInParent<PatientCard>()!=null));
            yield return null;
            if(!string.IsNullOrEmpty(FlowState.Result))
            {
                SurgerySession.Instance?.ClearPatient();
                if(protocolPanel!=null) protocolPanel.SetActive(true);
                if(boardHeader!=null) boardHeader.text="Результат операции";
                if(boardBody!=null) boardBody.text=FlowState.Result;
                FlowState.Result=null; FlowState.Patient=null; FlowState.Washed=false;
            }
        }

        public void EnsureSceneLayout(System.Func<Color, Material> materials = null)
        {
            var font = uiFont != null ? uiFont : WorldUI.FindFont();
            if (washButton == null) CreateWashStation(font, materials ?? WorldUI.CreateLayoutMaterial);
            if (panel != null) return;

            quizAnchor = new GameObject("Тест допуска").transform;
            quizAnchor.SetParent(transform, false);
            var camera = WorldUI.FindSceneCamera(gameObject.scene);
            if (camera != null) PositionQuiz(camera);
            panel = WorldUI.Panel("Панель теста", quizAnchor, quizAnchor.position, quizAnchor.rotation, 740, 590, font);
            title = WorldUI.Text(panel.transform,"Title","Допуск в операционную",new Vector2(0,248),new Vector2(680,65),36,font);
            question = WorldUI.Text(panel.transform,"Question","Вопрос о пациенте",new Vector2(0,115),new Vector2(680,155),29,font);
            closeButton = WorldUI.Button(panel.transform,"Закрыть",new Vector2(245,-252),new Vector2(190,55),font,out _);
            for (int i = 0; i < 5; i++)
            {
                var button = WorldUI.Button(panel.transform,$"Ответ {i + 1}",new Vector2(0,8-i*49),new Vector2(680,44),font,out var label);
                buttons.Add(button);
                labels.Add(label);
            }
        }

        private void CreateWashStation(TMP_FontAsset font, System.Func<Color, Material> material)
        {
            var washRoot = new GameObject("Умывальник").transform;
            washRoot.SetParent(transform, false);
            washRoot.position = washStationPosition;
            var baseObj=GameObject.CreatePrimitive(PrimitiveType.Cube);
            baseObj.name = "Тумба";
            baseObj.transform.SetParent(washRoot,false); baseObj.transform.localScale=new Vector3(.65f,.7f,.45f); baseObj.transform.localPosition=Vector3.down*.35f;
            baseObj.GetComponent<Renderer>().sharedMaterial=material(new Color(.65f,.76f,.79f));
            var sink=GameObject.CreatePrimitive(PrimitiveType.Cube);
            sink.name = "Раковина";
            sink.transform.SetParent(washRoot,false);sink.transform.localScale=new Vector3(.62f,.1f,.42f);
            sink.GetComponent<Renderer>().sharedMaterial=material(new Color(.88f,.94f,.95f));
            washButton=sink.AddComponent<XRSimpleInteractable>();
            var c=WorldUI.Panel("Табличка",washRoot,washRoot.position+Vector3.up*.45f,Quaternion.Euler(0,180,0),440,140,font);
            washLabel=WorldUI.Text(c.transform,"Instruction","Умывальник\nВыберите для мытья рук",Vector2.zero,new Vector2(405,125),28,font);
        }

        private void PositionQuiz(Camera camera)
        {
            if (door != null)
            {
                Vector3 doorPos = door.transform.position;
                Vector3 inRoomPos = new Vector3(Mathf.Max(doorPos.x + 1.05f, -15.0f), 1.50f, doorPos.z);
                quizAnchor.SetPositionAndRotation(inRoomPos, Quaternion.LookRotation(Vector3.left));
                return;
            }

            var direction = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up).normalized;
            if (direction.sqrMagnitude < .01f) direction = Vector3.forward;
            quizAnchor.SetPositionAndRotation(camera.transform.position + direction * 1.25f, Quaternion.LookRotation(direction));
        }

        public void OpenQuiz()
        {
            if(busy)return;
            patient=SurgerySession.Instance!=null?SurgerySession.Instance.SelectedPatient:null;
            var cam=Camera.main;if(cam==null){Debug.LogError("Surgery: no MainCamera");return;}
            PositionQuiz(cam);
            panel.worldCamera = cam;
            panel.gameObject.SetActive(true);
            title.text = "Допуск в операционную";
            foreach (var button in buttons) button.gameObject.SetActive(false);
            if(patient==null){question.text="Сначала закрепите карточку пациента на магнитной доске.";return;}
            var qs=patient.quizQuestions;
            if(qs==null||qs.Count==0){question.text="Для этого пациента вопросы ещё не настроены.";return;}
            foreach(var q in qs) if(q==null||q.answers==null||q.answers.Count==0||q.answers.Count>5||q.correctIndex<0||q.correctIndex>=q.answers.Count)
            {question.text="Вопросы настроены некорректно. Проверьте PatientData.";return;}
            index=score=0;required=Mathf.Min(2,qs.Count); ShowQuestion();
        }
        void ShowQuestion()
        {
            var q=patient.quizQuestions[index]; title.text=$"Вопрос {index+1} из {patient.quizQuestions.Count}";
            question.text=q.questionText;
            for(int i=0;i<buttons.Count;i++){buttons[i].gameObject.SetActive(i<q.answers.Count);buttons[i].interactable=true;buttons[i].image.color=WorldUI.Teal;if(i<q.answers.Count)labels[i].text=q.answers[i];}
        }
        void Answer(int choice)
        {
            if(busy||patient==null)return; busy=true;
            var q=patient.quizQuestions[index];bool correct=choice==q.correctIndex;
            if(correct)score++;
            foreach(var b in buttons)b.interactable=false;
            buttons[choice].image.color=correct?new Color(.14f,.65f,.36f):new Color(.83f,.22f,.22f);
            buttons[q.correctIndex].image.color=new Color(.14f,.65f,.36f);
            routine=StartCoroutine(Advance());
        }
        IEnumerator Advance()
        {
            yield return new WaitForSecondsRealtime(1.05f);
            index++; if(index<patient.quizQuestions.Count){busy=false;ShowQuestion();yield break;}
            foreach(var b in buttons)b.gameObject.SetActive(false);
            title.text=score>=required?"Допуск получен":"Допуск не получен";
            question.text=$"Результат: {score}/{patient.quizQuestions.Count}. "+(score>=required?"Переход в операционную…":"Изучите протокол и повторите тест.");
            if(score>=required)
            {
                yield return new WaitForSecondsRealtime(1.1f);
                if(SurgerySession.Instance==null || SurgerySession.Instance.SelectedPatient!=patient){title.text="Пациент изменён";question.text="Повторите тест для выбранного пациента.";busy=false;yield break;}
                FlowState.Patient=patient;FlowState.Result=null;
                SceneManager.LoadScene("Loc2_OperatingRoom");
            }
            busy=false;routine=null;
        }
        void Close(){if(routine!=null)StopCoroutine(routine);routine=null;busy=false;panel.gameObject.SetActive(false);}
        private void OnDestroy(){if(routine!=null)StopCoroutine(routine);}
    }
}




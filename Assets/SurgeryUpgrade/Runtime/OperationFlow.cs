using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace SurgeryUpgrade
{
    // Stylised VR game tasks, not a medical procedure or clinical training tool.
    public class OperationFlow : MonoBehaviour
    {
        public Transform bed;
        public Vector3 layoutOffset;
        public float layoutYawOffset;
        public TMP_FontAsset uiFont;
        public PatientData editorPreviewPatient;
        [SerializeField] private Transform mannequinPlacement;
        [SerializeField] private GameObject scalpelModel;
        [SerializeField] private GameObject needleHolderModel;
        [SerializeField] private GameObject fingerSensorModel;
        [SerializeField] private GameObject syringeModel;
        [SerializeField] private GameObject antisepticModel;
        [SerializeField] private GameObject gauzeModel;
        [SerializeField] private GameObject chestElectrodeModel;
        private enum Phase { Wash, Sterilize, Paint, Sensors, Monitor, Cut, Remove, Replace, Bleeding, Vitals, Stitch, Complete }
        private Phase phase;
        private PatientData patient;
        [SerializeField] private Transform zone;
        private TMP_FontAsset font;
        [SerializeField] private TMP_Text instructions, monitor;
        [SerializeField] private Canvas fade;
        private readonly Dictionary<string,Tool> tools=new();
        [SerializeField] private List<Tool> sceneTools = new();
        [SerializeField] private List<GameObject> cells=new(), path=new(), stitches=new();
        [SerializeField] private GameObject organProxy,replacementProxy,tray,sterilizer,bleedMarker,injectMarker;
        [SerializeField] private GameObject sensorA,sensorB;
        [SerializeField] private XRSimpleInteractable washButton, monitorButton;
        private readonly HashSet<int> painted=new();
        private readonly RaycastHit[] sprayHits = new RaycastHit[16];
        private int lineIndex,stitchIndex,errors;
        private bool sensorOne,sensorTwo,monitorOn,finishing,scalpelClean,needleClean;
        [SerializeField] private LineRenderer guide, thread;
        private float heldTime,activeTime,accuracySum; private int accuracyCount;
        private float barrelHeight;
        private float workAreaOffset;
        private Color teal=new(.08f,.65f,.62f), amber=new(.96f,.68f,.18f), mint=new(.25f,.82f,.47f), pale=new(.82f,.9f,.93f), red=new(.86f,.18f,.24f);
        private Vector3 WorkPoint(float x, float height, float z) => new Vector3(x, barrelHeight + height, z + workAreaOffset);
        private System.Func<Color, Material> layoutMaterial;
        [System.Serializable]
        private class Tool { public string id; public GameObject go; public XRGrabInteractable grab; public Transform tip; public Rigidbody rb; }
        private Material Mat(Color c) => layoutMaterial != null ? layoutMaterial(c) : WorldUI.CreateLayoutMaterial(c);
        private GameObject Shape(string name,PrimitiveType type,Vector3 position,Vector3 scale,Color color,Transform parent=null)
        {
            var o=GameObject.CreatePrimitive(type);o.name=name;o.transform.SetParent(parent!=null?parent:zone,false);o.transform.localPosition=position;o.transform.localScale=scale;
            o.GetComponent<Renderer>().sharedMaterial=Mat(color);return o;
        }
        private void ColorOf(GameObject o,Color c){if(o!=null&&o.TryGetComponent<Renderer>(out var r))r.material.color=c;}
        private Vector3 W(Vector3 local)=>zone.TransformPoint(local);
        private bool Near(Tool t,Vector3 position,float dist=.075f)=>t!=null&&t.grab!=null&&t.grab.isSelected&&Vector3.Distance(t.tip.position,position)<dist;
        private Tool MakeTool(string id,PrimitiveType shape,Vector3 pos,Vector3 scale,Color color,Vector3 tip,
            GameObject visualPrefab = null)
        {
            var root=new GameObject(id);root.SetActive(false);root.transform.SetParent(zone,false);root.transform.localPosition=pos;
            var rb=root.AddComponent<Rigidbody>();rb.useGravity=false;rb.mass=.12f;rb.linearDamping=8;rb.angularDamping=8;
            var xr=root.AddComponent<XRGrabInteractable>();xr.throwOnDetach=false;xr.colliders.Clear();

            Transform workingPoint;
            if (visualPrefab != null)
            {
                #if UNITY_EDITOR
                var visual = Application.isPlaying ? Instantiate(visualPrefab, root.transform, false)
                    : (GameObject)UnityEditor.PrefabUtility.InstantiatePrefab(visualPrefab, root.transform);
                #else
                var visual = Instantiate(visualPrefab, root.transform, false);
                #endif
                xr.colliders.AddRange(visual.GetComponentsInChildren<Collider>());
                xr.attachTransform = visual.transform.Find("Grip");
                workingPoint = visual.transform.Find("Tip");
            }
            else
            {
                var model=Shape(id+" / корпус",shape,Vector3.zero,scale,color,root.transform);
                model.GetComponent<Collider>().enabled=false;
                var collider=root.AddComponent<BoxCollider>();collider.size=scale*1.12f;
                xr.colliders.Add(collider);
                workingPoint = new GameObject("Tip").transform;
                workingPoint.SetParent(root.transform, false);
                workingPoint.localPosition = tip;
            }

            var t=new Tool{id=id,go=root,grab=xr,tip=workingPoint,rb=rb};
            sceneTools.Add(t);
            root.SetActive(true);
            return t;
        }
        private XRSimpleInteractable Station(string name,Vector3 p,Vector3 size,Color color)
        {
            var g=Shape(name,PrimitiveType.Cube,p,size,color);
            return g.AddComponent<XRSimpleInteractable>();
        }
        private LineRenderer MakeLine(string name, Color c, float width)
        {
            var obj=new GameObject(name);obj.transform.SetParent(zone,false);
            var line=obj.AddComponent<LineRenderer>();line.useWorldSpace=false;line.sharedMaterial=Mat(c);
            line.startWidth=width;line.endWidth=width;line.numCapVertices=4;line.positionCount=0;return line;
        }
        private GameObject SetLabel(string name,Vector3 p,string text,float width=310)
        {
            var c=WorldUI.Panel(name,zone,W(p),zone.rotation, width,90,font);
            WorldUI.Text(c.transform,"Name",text,Vector2.zero,new Vector2(width-20,80),23,font).alignment=TextAlignmentOptions.Center;
            return c.gameObject;
        }
        private void Start()
        {
            patient=FlowState.Patient!=null?FlowState.Patient:SurgerySession.Instance?.SelectedPatient;
            #if UNITY_EDITOR
            if(patient==null)patient=editorPreviewPatient;
#endif
            EnsureSceneLayout();
            foreach (var tool in sceneTools) tools.Add(tool.id, tool);
            washButton.selectEntered.AddListener(_=>{if(phase==Phase.Wash){FlowState.Washed=true;Next(Phase.Sterilize);}});
            monitorButton.selectEntered.AddListener(_=>{if(phase==Phase.Monitor){monitorOn=true;Next(Phase.Cut);}else if(phase==Phase.Sensors)errors++;});
            UpdateGuide();
            thread.positionCount = 0;
            tools["Удаляемая деталь"].go.SetActive(false);
            replacementProxy.SetActive(false);
            fade.gameObject.SetActive(false);
            if(patient==null){UpdateVisibility();instructions.text="Пациент не выбран. Вернитесь в предоперационную через дверь.";return;}
            phase=FlowState.Washed?Phase.Sterilize:Phase.Wash; Show();
        }

        public void EnsureSceneLayout(System.Func<Color, Material> materials = null)
        {
            if (zone != null) return;

            font=uiFont!=null?uiFont:WorldUI.FindFont();
            zone=new GameObject("Игровые объекты").transform;
            zone.SetParent(transform, false);
            var layout = GetLayoutPose();
            zone.SetPositionAndRotation(layout.position, layout.rotation);
            layoutMaterial = materials;
            try { BuildRoom(); }
            finally { layoutMaterial = null; }
        }

        public Pose GetLayoutPose()
        {
            // Determine the top and the long axis of the existing surgical bed.
            var tableTop = bed == null ? null : bed.Find("surgical_bed");
            var b = tableTop != null ? tableTop.GetComponent<Renderer>() : bed?.GetComponentInChildren<Renderer>();
            Vector3 center=b!=null?b.bounds.center:Vector3.zero;
            float top=b!=null?b.bounds.max.y:.85f;
            bool alongX=b!=null&&b.bounds.size.x>b.bounds.size.z;
            return new Pose(new Vector3(center.x,top+.04f,center.z)+layoutOffset,Quaternion.Euler(0,(alongX?90:0)+layoutYawOffset,0));
        }

        private void CreateMannequin()
        {
            if (mannequinPlacement != null) return;

            Shape("Манекен: туловище",PrimitiveType.Cube,new Vector3(0,.13f,.06f),new Vector3(.48f,.23f,.86f),new Color(.64f,.78f,.76f));
            Shape("Манекен: голова",PrimitiveType.Sphere,new Vector3(0,.15f,.67f),new Vector3(.25f,.26f,.29f),new Color(.74f,.85f,.81f));
            Shape("Манекен: левая рука",PrimitiveType.Capsule,new Vector3(-.34f,.12f,.1f),new Vector3(.11f,.24f,.11f),pale).transform.localRotation=Quaternion.Euler(90,0,0);
            Shape("Манекен: правая рука",PrimitiveType.Capsule,new Vector3(.34f,.12f,.1f),new Vector3(.11f,.24f,.11f),pale).transform.localRotation=Quaternion.Euler(90,0,0);
            Shape("Манекен: нижняя часть",PrimitiveType.Cube,new Vector3(0,.1f,-.64f),new Vector3(.4f,.17f,.52f),new Color(.38f,.64f,.65f));
        }

        private void BuildRoom()
        {
            CreateMannequin();
            bool hasModel = mannequinPlacement != null;
            barrelHeight = hasModel ? .20f : .255f;
            workAreaOffset = hasModel ? .22f : 0f;
            Shape("Рабочая зона",PrimitiveType.Cube,WorkPoint(0,0,-.06f),new Vector3(.34f,.014f,.39f),new Color(.22f,.34f,.37f));
            // Paintable mask: the individual tiles are the progress mask.
            for(int z=0;z<5;z++)for(int x=0;x<5;x++)
                cells.Add(Shape("Маска "+(z*5+x),PrimitiveType.Cube,WorkPoint(-.136f+x*.068f,.015f,-.216f+z*.078f),new Vector3(.063f,.008f,.073f),new Color(.66f,.79f,.79f)));
            for(int i=0;i<9;i++)
            {
                var p=WorkPoint(0,.039f,-.22f+i*.042f);
                path.Add(Shape("Маркер линии "+i,PrimitiveType.Sphere,p,Vector3.one*.026f,amber));
            }
            guide=MakeLine("Линия задания",amber,.009f);
            thread=MakeLine("Нить",mint,.008f);
            for(int i=0;i<6;i++)stitches.Add(Shape("Точка шва "+(i+1),PrimitiveType.Sphere,WorkPoint((i%2==0?-.065f:.065f),.04f,-.21f+i*.067f),Vector3.one*.032f,amber));
            organProxy=Shape("Зона установки сменной детали",PrimitiveType.Sphere,WorkPoint(0,.055f,-.04f),new Vector3(.12f,.075f,.15f),new Color(.92f,.56f,.29f));
            sensorA=Shape("Зона датчика: рука",PrimitiveType.Sphere,hasModel ? new Vector3(-.23f,.112f,.10f) : new Vector3(-.34f,.23f,.2f),Vector3.one*.055f,amber);
            sensorB=Shape("Зона датчика: грудь",PrimitiveType.Sphere,hasModel ? new Vector3(.12f,.20f,.39f) : new Vector3(.13f,.27f,.32f),Vector3.one*.055f,amber);
            bleedMarker=Shape("Индикатор события",PrimitiveType.Sphere,WorkPoint(.05f,.044f,-.02f),Vector3.one*.08f,red);
            injectMarker=Shape("Зона шприца",PrimitiveType.Sphere,hasModel ? new Vector3(.235f,.125f,-.11f) : new Vector3(.34f,.245f,.12f),Vector3.one*.065f,amber);

            var workbench=Shape("Рабочий столик",PrimitiveType.Cube,new Vector3(.86f,-.08f,0),new Vector3(.64f,.12f,1.1f),new Color(.55f,.65f,.68f));
            tray=Shape("Лоток",PrimitiveType.Cube,new Vector3(.79f,.03f,-.36f),new Vector3(.28f,.05f,.24f),new Color(.15f,.37f,.42f));
            sterilizer=Shape("Стерилизатор",PrimitiveType.Cube,new Vector3(1.05f,.09f,.45f),new Vector3(.28f,.21f,.28f),new Color(.65f,.77f,.8f));
            var sterilizerLabel=SetLabel("Табличка стерилизатора",new Vector3(1.05f,.35f,.48f),"СТЕРИЛИЗАТОР",340);
            var trayLabel=SetLabel("Табличка лотка",new Vector3(.78f,.25f,-.36f),"ЛОТОК");
            var fridge=Shape("Холодильная камера",PrimitiveType.Cube,new Vector3(-.98f,.15f,-.58f),new Vector3(.43f,.65f,.44f),new Color(.58f,.72f,.81f));
            var fridgeLabel=SetLabel("Табличка камеры",new Vector3(-.98f,.56f,-.57f),"ХОЛОДИЛЬНАЯ КАМЕРА",400);
            washButton=Station("Умывальник / обработать руки",new Vector3(-.85f,.06f,.68f),new Vector3(.32f,.11f,.27f),teal);
            var washLabel=SetLabel("Табличка умывальника",new Vector3(-.85f,.3f,.68f),"ОБРАБОТАТЬ РУКИ",380);
            monitorButton=Station("Включить монитор",new Vector3(-.78f,.12f,.3f),new Vector3(.24f,.10f,.18f),teal);
            var monitorLabel=SetLabel("Табличка кнопки монитора",new Vector3(-.78f,.33f,.3f),"МОНИТОР");
            MakeTool("Антисептик",PrimitiveType.Cylinder,new Vector3(.64f,.12f,.36f),new Vector3(.065f,.09f,.065f),teal,new Vector3(0,-.10f,0),antisepticModel);
            MakeTool("Скальпель",PrimitiveType.Cube,new Vector3(.83f,.08f,.16f),new Vector3(.035f,.035f,.18f),pale,new Vector3(0,0,.10f),scalpelModel);
            MakeTool("Датчик 1",PrimitiveType.Sphere,new Vector3(.68f,.06f,.12f),new Vector3(.065f,.04f,.065f),amber,Vector3.zero,fingerSensorModel);
            MakeTool("Датчик 2",PrimitiveType.Sphere,new Vector3(.68f,.06f,-.02f),new Vector3(.065f,.04f,.065f),amber,Vector3.zero,chestElectrodeModel);
            MakeTool("Тампон",PrimitiveType.Sphere,new Vector3(.91f,.07f,-.03f),Vector3.one*.075f,pale,Vector3.zero,gauzeModel);
            MakeTool("Шприц",PrimitiveType.Cylinder,new Vector3(1.08f,.12f,-.13f),new Vector3(.032f,.085f,.032f),teal,new Vector3(0,-.10f,0),syringeModel);
            MakeTool("Игла и нить",PrimitiveType.Cube,new Vector3(.98f,.08f,.14f),new Vector3(.026f,.026f,.16f),new Color(.65f,.85f,.92f),new Vector3(0,0,.09f),needleHolderModel);
            MakeTool("Удаляемая деталь",PrimitiveType.Sphere,WorkPoint(0,.06f,-.04f),new Vector3(.10f,.075f,.12f),new Color(.92f,.56f,.29f),Vector3.zero);
            var repl=MakeTool("Новая деталь",PrimitiveType.Sphere,new Vector3(-.98f,.53f,-.58f),new Vector3(.10f,.075f,.12f),mint,Vector3.zero);
            replacementProxy=repl.go;
            var c=WorldUI.Panel("Панель операции",zone,W(new Vector3(.15f,.62f,.86f)),zone.rotation,720,260,font);
            instructions=WorldUI.Text(c.transform,"Task","Задание операции",Vector2.zero,new Vector2(670,225),31,font);
            var m=WorldUI.Panel("Монитор",zone,W(new Vector3(-.68f,.56f,.50f)),zone.rotation,410,220,font);
            monitor=WorldUI.Text(m.transform,"Readout","МОНИТОР ВЫКЛ.",Vector2.zero,new Vector2(375,200),31,font);
            Group("Инструменты и детали", sceneTools.Select(tool => tool.go).ToArray());
            Group("Оборудование и панели", workbench, tray, trayLabel, sterilizer, sterilizerLabel,
                fridge, fridgeLabel, washButton.gameObject, washLabel, monitorButton.gameObject, monitorLabel, c.gameObject, m.gameObject);
            Group("Маска обработки", cells.ToArray());
            Group("Линия задания", path.Append(guide.gameObject).ToArray());
            Group("Точки шва", stitches.Append(thread.gameObject).ToArray());
            Group("Метки и зоны", sensorA, sensorB, bleedMarker, injectMarker, organProxy);
            UpdateGuide();
            thread.positionCount = stitches.Count;
            for (int i = 0; i < stitches.Count; i++)
                thread.SetPosition(i, thread.transform.InverseTransformPoint(stitches[i].transform.position));
            fade=WorldUI.Panel("Затемнение при переходе",zone,W(new Vector3(0,0,-.8f)),zone.rotation,2000,2000,font);
            fade.transform.Find("Background").GetComponent<Image>().color=Color.clear;
        }

        private void Group(string name, params GameObject[] objects)
        {
            var group = new GameObject(name).transform;
            group.SetParent(zone, false);
            foreach (var item in objects) item.transform.SetParent(group, true);
        }

        private void UpdateGuide()
        {
            guide.positionCount = path.Count;
            for (int i = 0; i < path.Count; i++)
                guide.SetPosition(i, guide.transform.InverseTransformPoint(path[i].transform.position));
        }

        private void ScoreLine(Vector3 tip)
        {
            float closest = float.PositiveInfinity;
            for (int i = 1; i < path.Count; i++)
            {
                var start = path[i - 1].transform.position;
                var end = path[i].transform.position;
                var segment = end - start;
                float length = segment.magnitude;
                if (length < .001f) continue;

                var direction = segment / length;
                float along = Vector3.Dot(tip - start, direction);
                if (along < -.06f || along > length + .06f) continue;

                var offset = tip - (start + direction * along);
                if (Mathf.Abs(Vector3.Dot(offset, zone.up)) >= .09f) continue;
                closest = Mathf.Min(closest, Vector3.ProjectOnPlane(offset, zone.up).magnitude);
            }
            if (float.IsPositiveInfinity(closest)) return;
            accuracySum += Mathf.Clamp01(1 - closest / .14f);
            accuracyCount++;
        }
        private void Next(Phase p){phase=p;heldTime=0;Show();}
        private void Show()
        {
            UpdateVisibility();
            if(patient==null)return;
            string task=phase switch {
                Phase.Wash=>"Выберите станцию обработки рук.",
                Phase.Sterilize=>"Возьмите скальпель и иглу по очереди, поместите в стерилизатор.",
                Phase.Paint=>"Проведите антисептиком над всеми ячейками зоны.",
                Phase.Sensors=>"Перенесите два датчика к подсвеченным точкам.",
                Phase.Monitor=>"Включите монитор.",
                Phase.Cut=>"Проведите кончиком инструмента по маркерам линии по порядку.",
                Phase.Remove=>"Возьмите выделенную деталь и перенесите в лоток.",
                Phase.Replace=>"Возьмите новую деталь из камеры и поместите в рабочую область.",
                Phase.Bleeding=>"Игровое событие: удерживайте тампон на красной точке.",
                Phase.Vitals=>"Игровое событие: приложите шприц к подсвеченной точке.",
                Phase.Stitch=>"Соедините точки иглой по порядку, от первой активной точки.",
                _=>"Сценарий завершён"
            };
            instructions.text=patient.fullName+"\n"+task;
            if(phase==Phase.Cut)ColorOf(path[0],teal);
            if(phase==Phase.Stitch)ColorOf(stitches[0],teal);
        }
        private void UpdateVisibility()
        {
            if(guide!=null)guide.gameObject.SetActive(phase==Phase.Cut); if(thread!=null)thread.gameObject.SetActive(phase==Phase.Stitch||phase==Phase.Complete); foreach(var c in cells)c.SetActive(phase==Phase.Paint);
            foreach(var p in path)p.SetActive(phase==Phase.Cut);
            foreach(var s in stitches)s.SetActive(phase==Phase.Stitch);
            if(sensorA!=null)sensorA.SetActive(phase==Phase.Sensors&&!sensorOne);
            if(sensorB!=null)sensorB.SetActive(phase==Phase.Sensors&&!sensorTwo);
            if(organProxy!=null)organProxy.SetActive(false);
            if(bleedMarker!=null)bleedMarker.SetActive(phase==Phase.Bleeding);
            if(injectMarker!=null)injectMarker.SetActive(phase==Phase.Vitals);
            if(replacementProxy!=null&&phase==Phase.Replace)replacementProxy.SetActive(true);
            if(tools.TryGetValue("Удаляемая деталь",out var rem)&&phase==Phase.Remove)rem.go.SetActive(true);
        }
        private void Snap(Tool t,Vector3 world)
        {
            t.grab.enabled=false;t.rb.isKinematic=true;t.go.transform.position+=world-t.tip.position;
        }
        private void PaintCell(Tool antiseptic)
        {
            var origin = antiseptic.tip.position + Vector3.up * .015f;
            float range = antisepticModel != null ? .22f : .16f;
            int hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, sprayHits, range);
            Collider nearest = null;
            float nearestDistance = float.PositiveInfinity;
            for (int i = 0; i < hitCount; i++)
            {
                var hit = sprayHits[i];
                if (hit.distance >= nearestDistance || hit.collider.transform.IsChildOf(antiseptic.go.transform))
                    continue;

                nearest = hit.collider;
                nearestDistance = hit.distance;
            }

            if (nearest == null) return;
            int cellIndex = cells.IndexOf(nearest.gameObject);
            if (cellIndex >= 0 && painted.Add(cellIndex))
                ColorOf(cells[cellIndex], mint);
        }
        private void Update()
        {
            if(patient==null||finishing||instructions==null)return;
            activeTime+=Time.deltaTime;
            if(monitorOn)
            {
                int pulse=phase==Phase.Vitals?122:84+Mathf.RoundToInt(Mathf.Sin(Time.time*1.5f)*3);
                monitor.text=$"МОНИТОР (СИМУЛЯЦИЯ)\nПульс  {pulse}\nSpO<sub>2</sub>  {(phase==Phase.Vitals?89:98)}%";
                monitor.color=phase==Phase.Vitals?red:WorldUI.Ink;
            }
            switch(phase)
            {
                case Phase.Sterilize:
                    if(Near(tools["Скальпель"],sterilizer.transform.position,.22f))scalpelClean=true;
                    if(Near(tools["Игла и нить"],sterilizer.transform.position,.22f))needleClean=true;
                    instructions.text=$"Стерилизация инструментов: {(scalpelClean?1:0)+(needleClean?1:0)}/2";
                    if(scalpelClean&&needleClean){ColorOf(sterilizer,mint);Next(Phase.Paint);}break;
                case Phase.Paint:
                    var antiseptic=tools["Антисептик"];
                    if(antiseptic.grab.isSelected)
                        PaintCell(antiseptic);
                    instructions.text=$"{patient.fullName}\nОбработка области: {painted.Count}/{cells.Count} ({painted.Count*100/cells.Count}%)";
                    if(painted.Count==cells.Count)Next(Phase.Sensors);break;
                case Phase.Sensors:
                    if(!sensorOne&&Near(tools["Датчик 1"],sensorA.transform.position,.065f)){Snap(tools["Датчик 1"],sensorA.transform.position);sensorOne=true;sensorA.SetActive(false);}
                    if(!sensorTwo&&Near(tools["Датчик 2"],sensorB.transform.position,.065f)){Snap(tools["Датчик 2"],sensorB.transform.position);sensorTwo=true;sensorB.SetActive(false);}
                    if(sensorOne&&sensorTwo)Next(Phase.Monitor);break;
                case Phase.Cut:
                    var scalpel=tools["Скальпель"];
                    if(scalpel.grab.isSelected)
                    {
                        ScoreLine(scalpel.tip.position);
                        if(Near(scalpel,path[lineIndex].transform.position,.028f))
                        {
                            ColorOf(path[lineIndex],mint);lineIndex++;
                            if(lineIndex==path.Count){Next(Phase.Remove);break;}
                            ColorOf(path[lineIndex],teal);
                        }
                    }
                    instructions.text=$"Линия: {lineIndex}/{path.Count}\nТочность: {(accuracyCount>0?Mathf.RoundToInt(accuracySum/accuracyCount*100):0)}%";break;
                case Phase.Remove:
                    if(Near(tools["Удаляемая деталь"],tray.transform.position,.16f))
                    {Snap(tools["Удаляемая деталь"],tray.transform.position+Vector3.up*.07f);ColorOf(tray,mint);if(patient.needsOrganFromFridge)Next(Phase.Replace);else AfterIntervention();}break;
                case Phase.Replace:
                    var replacementPosition = organProxy.transform.position;
                    if(Near(tools["Новая деталь"],replacementPosition,.10f))
                    {Snap(tools["Новая деталь"],replacementPosition);AfterIntervention();}break;
                case Phase.Bleeding:
                    heldTime=Near(tools["Тампон"],bleedMarker.transform.position,.095f)?heldTime+Time.deltaTime:0;
                    instructions.text=$"Игровое событие: удерживайте тампон\n{Mathf.Min(heldTime,3f):F1} / 3 сек.";
                    if(heldTime>=3)Next(patient.hasVitalsDrop?Phase.Vitals:Phase.Stitch);break;
                case Phase.Vitals:
                    heldTime=Near(tools["Шприц"],injectMarker.transform.position,.075f)?heldTime+Time.deltaTime:0;
                    instructions.text=$"Игровое событие: удерживайте шприц на метке\n{Mathf.Min(heldTime,1.5f):F1} / 1.5 сек.";
                    if(heldTime>=1.5f)Next(Phase.Stitch);break;
                case Phase.Stitch:
                    if(Near(tools["Игла и нить"],stitches[stitchIndex].transform.position,.035f))
                    {
                        ColorOf(stitches[stitchIndex],mint);thread.positionCount=stitchIndex+1;thread.SetPosition(stitchIndex,thread.transform.InverseTransformPoint(stitches[stitchIndex].transform.position));stitchIndex++;
                        if(stitchIndex==stitches.Count){StartCoroutine(Finish());break;}
                        ColorOf(stitches[stitchIndex],teal);
                    }
                    instructions.text=$"Шов: {stitchIndex}/{stitches.Count} точек";break;
            }
        }
        private void AfterIntervention(){Next(patient.hasBleedingRisk?Phase.Bleeding:patient.hasVitalsDrop?Phase.Vitals:Phase.Stitch);}
        private IEnumerator Finish()
        {
            finishing=true;phase=Phase.Complete;Show();
            FlowState.MarkCured(patient);
            int precision=accuracyCount>0?Mathf.RoundToInt(accuracySum/accuracyCount*100):0;
            FlowState.Result=$"Пациент: {patient.fullName}\nСтатус: Пациент вылечен\nСценарий завершён\nТочность линии: {precision}%\nТочки шва: {stitchIndex}/{stitches.Count}\nВремя: {Mathf.RoundToInt(activeTime)} сек.\nОшибки: {errors}";
            instructions.text="Готово! Возвращение в предоперационную…";
            yield return new WaitForSecondsRealtime(1.2f);
            var cam=Camera.main;
            if(cam!=null)
            {
                fade.transform.SetParent(cam.transform,false);
                fade.transform.SetLocalPositionAndRotation(Vector3.forward*.45f,Quaternion.identity);
                fade.worldCamera=cam;
                fade.gameObject.SetActive(true);
                var img=fade.transform.Find("Background").GetComponent<Image>();
                for(float a=0;a<1;a+=Time.unscaledDeltaTime){img.color=new Color(0,0,0,a);yield return null;}
                img.color=Color.black;
            }
            SceneManager.LoadScene("Loc1_PreOp");
        }
    }
}





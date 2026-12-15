using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace LastLight
{
    public sealed class HarborGame : MonoBehaviour
    {
        public static readonly Vector2 Port = new Vector2(-12,0);
        private static readonly Vector2 Lamp = new Vector2(-9,0);
        public Vector2 Aim { get; private set; } = Vector2.zero;
        public int Night { get; private set; } = 1;
        public float Elapsed { get; private set; }
        private enum Phase { Briefing, Sailing, Debrief, Won, Lost }
        private Phase phase;
        private readonly List<Vessel> ships = new List<Vessel>();
        private readonly List<Vector3> rocks = new List<Vector3>();
        private readonly List<LineRenderer> beamLines = new List<LineRenderer>();
        private Camera view;
        private float fuel = 100, integrity = 100, spawnTimer, noticeTime;
        private int parts, people, saved, lost, spawned;
        private bool wide, lampOn, paused;
        private string notice = "";
        private const float ShiftLength = 100;
        private int Quota => 3 + Night;
        private int ShipCount => 7 + Night;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Object.FindAnyObjectByType<HarborGame>() == null)
                new GameObject("Last Light").AddComponent<HarborGame>();
        }

        private void Start()
        {
            Application.targetFrameRate = 60;
            view = new GameObject("Harbor Camera").AddComponent<Camera>();
            view.tag = "MainCamera";
            view.orthographic = true;
            view.orthographicSize = 12;
            view.transform.position = new Vector3(0,35,-12);
            view.transform.LookAt(Vector3.zero);
            view.backgroundColor = new Color(.025f,.06f,.1f);
            view.clearFlags = CameraClearFlags.SolidColor;
            Visuals.Box("Sea",transform,new Vector3(0,-.6f,0),new Vector3(80,.2f,50),new Color(.035f,.14f,.20f));
            for (int i=0;i<45;i++)
            {
                float x = -18 + (i*7.37f)%36, z = -11 + (i*3.17f)%22;
                Visuals.Line("Wave",transform,new Color(.12f,.28f,.34f),.035f,new Vector3(x,-.3f,z),new Vector3(x+.7f,-.3f,z));
            }
            Visuals.Box("Island",transform,new Vector3(-10.8f,-.15f,0),new Vector3(2.5f,.6f,3),new Color(.24f,.29f,.29f));
            Visuals.Box("Tower",transform,new Vector3(-9,1,0),new Vector3(.7f,2.5f,.7f),new Color(.88f,.82f,.66f));
            Visuals.Box("Lantern",transform,new Vector3(-9,2.4f,0),new Vector3(1,.3f,1),new Color(1,.8f,.3f));
            Visuals.Box("Harbor",transform,new Vector3(-12,-.1f,0),new Vector3(2,.1f,2.7f),new Color(.12f,.6f,.52f));
            AddRock(-3,0,1.1f); AddRock(3,4,1); AddRock(5,-4,1.2f); AddRock(-1,-6,.8f); AddRock(9,1,.8f);
            for(int i=0;i<19;i++) beamLines.Add(Visuals.Line("Beam",transform,new Color(1,.8f,.25f,.14f),.12f,Vector3.zero,Vector3.zero));
            Notify("Проведите суда в зелёную гавань слева от маяка.");
        }

        private void AddRock(float x,float z,float radius)
        {
            rocks.Add(new Vector3(x,z,radius));
            var rock = Visuals.Box("Reef",transform,new Vector3(x,.05f,z),new Vector3(radius*1.5f,.8f,radius*1.5f),new Color(.31f,.4f,.43f));
            rock.transform.rotation = Quaternion.Euler(0,35,0);
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) paused = !paused;
            if (keyboard != null && keyboard.spaceKey.wasPressedThisFrame) wide = !wide;
            if (Mouse.current != null)
            {
                Ray ray = view.ScreenPointToRay(Mouse.current.position.ReadValue());
                if(new Plane(Vector3.up,Vector3.zero).Raycast(ray,out float distance))
                {
                    Vector3 point = ray.GetPoint(distance);
                    Aim = new Vector2(point.x,point.z);
                }
            }
            lampOn = phase == Phase.Sailing && !paused && fuel > 0 && Mouse.current != null && Mouse.current.leftButton.isPressed;
            DrawBeam();
            if(phase != Phase.Sailing || paused) return;
            float dt = Time.deltaTime;
            Elapsed += dt;
            if(lampOn) fuel = Mathf.Max(0,fuel-dt*(wide ? 1.15f : .5f)*(1+(100-integrity)/100));
            integrity = Mathf.Max(0,integrity-dt*.04f*Night);
            spawnTimer -= dt;
            if(spawnTimer<=0 && spawned<ShipCount)
            {
                Spawn();
                spawnTimer = 8;
            }
            for(int i=ships.Count-1;i>=0;i--) if(i<ships.Count) ships[i].Tick(dt);
            for(int i=ships.Count-1;i>=0;i--)
                for(int j=i-1;j>=0;j--)
                    if(i<ships.Count && Vector2.Distance(ships[i].Position,ships[j].Position)<ships[i].Radius+ships[j].Radius)
                    {
                        var a=ships[i]; var b=ships[j]; Lose(a,"Столкновение судов"); Lose(b,"Столкновение судов"); break;
                    }
            if(integrity<=0) phase=Phase.Lost;
            else if(Elapsed>=ShiftLength || (spawned==ShipCount && ships.Count==0)) EndNight();
        }

        private void Spawn()
        {
            Cargo cargo = (Cargo)(spawned%3);
            float z = new float[]{7,-7,3,-3,9,-9,0,5,-5,8}[spawned%10];
            var ship = new GameObject(cargo.ToString()).AddComponent<Vessel>();
            ship.transform.SetParent(transform);
            ship.Setup(this,cargo,new Vector2(17,z));
            ships.Add(ship); spawned++;
            Notify(cargo==Cargo.People ? "Пассажирское судно: +8 эвакуированных" : cargo==Cargo.Fuel ? "Танкер: +35 топлива" : "Ремонтное судно: +2 запчасти");
        }

        public bool InBeam(Vector2 position)
        {
            Vector2 direction = position-Lamp;
            return lampOn && direction.magnitude<32 && Vector2.Angle(Aim-Lamp,direction)<(wide?18:7);
        }
        public bool HitsRock(Vector2 p,float radius)
        {
            foreach(var rock in rocks) if(Vector2.Distance(p,new Vector2(rock.x,rock.y))<rock.z*.75f+radius) return true;
            return false;
        }
        public void Rescue(Vessel ship)
        {
            if(!ships.Remove(ship)) return;
            saved++;
            if(ship.Cargo==Cargo.People) people+=8;
            if(ship.Cargo==Cargo.Fuel) fuel=Mathf.Min(150,fuel+35);
            if(ship.Cargo==Cargo.Parts) parts+=2;
            Notify("Спасено: "+Label(ship.Cargo)); Destroy(ship.gameObject);
        }
        public void Lose(Vessel ship,string reason)
        {
            if(!ships.Remove(ship)) return;
            lost++; integrity=Mathf.Max(0,integrity-8); Notify(reason+" · аварийная нагрузка на маяк −8%"); Destroy(ship.gameObject);
        }
        private void EndNight()
        {
            lost+=ships.Count;
            foreach(var ship in ships) Destroy(ship.gameObject);
            ships.Clear();
            phase = saved<Quota ? Phase.Lost : Night==3 ? Phase.Won : Phase.Debrief;
        }
        private void BeginNight()
        {
            saved=lost=spawned=0; Elapsed=0; spawnTimer=1; paused=false; phase=Phase.Sailing;
        }
        private void Restart()
        {
            foreach(var ship in ships) Destroy(ship.gameObject);
            ships.Clear(); Night=1; fuel=100; integrity=100; parts=people=saved=lost=0; paused=false; phase=Phase.Briefing;
        }
        private void Notify(string text) { notice=text; noticeTime=Time.unscaledTime+5; }
        private static string Label(Cargo cargo) => cargo==Cargo.People ? "пассажиры" : cargo==Cargo.Fuel ? "топливо" : "запчасти";

        private void DrawBeam()
        {
            float angle = Mathf.Atan2(Aim.y-Lamp.y,Aim.x-Lamp.x);
            float half = (wide?18:7)*Mathf.Deg2Rad;
            for(int i=0;i<beamLines.Count;i++)
            {
                var line=beamLines[i]; line.enabled=lampOn;
                float a=angle-half+2*half*i/(beamLines.Count-1);
                line.SetPosition(0,new Vector3(Lamp.x,.1f,Lamp.y));
                line.SetPosition(1,new Vector3(Lamp.x+Mathf.Cos(a)*32,.1f,Lamp.y+Mathf.Sin(a)*32));
            }
        }

        private void OnGUI()
        {
            float scale = Mathf.Min(Screen.width/1280f,Screen.height/720f);
            GUI.matrix=Matrix4x4.TRS(Vector3.zero,Quaternion.identity,Vector3.one*scale);
            float w=Screen.width/scale, h=Screen.height/scale;
            var text = new GUIStyle(GUI.skin.label){fontSize=18,wordWrap=true};
            var title = new GUIStyle(text){fontSize=28,fontStyle=FontStyle.Bold};
            var button = new GUIStyle(GUI.skin.button){fontSize=18};
            GUI.Box(new Rect(12,12,w-24,88),"");
            GUI.Label(new Rect(28,20,400,36),"ПОСЛЕДНИЙ СВЕТ",title);
            GUI.Label(new Rect(28,60,w-56,32),$"Ночь {Night}/3    Спасено {saved}/{Quota}    Потери {lost}    Эвакуировано {people}",text);
            GUI.Label(new Rect(w-560,25,540,35),$"Топливо {fuel:0}   Маяк {integrity:0}%   Запчасти {parts}",text);
            GUI.Label(new Rect(w-190,60,170,30),$"До рассвета {Mathf.Max(0,ShiftLength-Elapsed):0} с",text);
            foreach(var ship in ships)
            {
                Vector3 p=view.WorldToScreenPoint(ship.transform.position+Vector3.forward*.8f);
                GUI.Label(new Rect(p.x/scale-65,(Screen.height-p.y)/scale,150,30),Label(ship.Cargo),text);
            }
            GUI.Box(new Rect(12,h-88,w-24,76),"");
            GUI.Label(new Rect(28,h-80,w-56,30),"ЛКМ + мышь — светить и направлять к курсору · ПРОБЕЛ — "+(wide?"широкий":"узкий")+" луч · ESC — пауза",text);
            GUI.Label(new Rect(28,h-48,w-56,32),Time.unscaledTime<noticeTime?notice:"Голубые суда: люди · жёлтые: топливо · зелёные: запчасти. Гавань — зелёная площадка слева.",text);
            if(phase==Phase.Sailing && !paused) return;
            float x=(w-620)/2, y=(h-390)/2;
            GUI.Box(new Rect(x,y,620,390),"");
            string heading=paused?"Пауза":phase==Phase.Briefing?"Ночная эвакуация":phase==Phase.Debrief?"Между сменами":phase==Phase.Won?"Эвакуация завершена":"Смена провалена";
            GUI.Label(new Rect(x+24,y+20,580,45),heading,title);
            string body=phase==Phase.Briefing?"Проведите корабли в гавань слева. В луче они поворачивают к курсору, вне луча идут прямо. Обводите скалы поэтапно.\n\nПройдите 3 ночи, спасая минимум 4, 5 и 6 судов. Топливо и запчасти сохраняются между ночами. Начиная со второй ночи действует течение.":phase==Phase.Debrief?$"Спасено {saved} судов. В запасе {fuel:0} топлива и {parts} запчастей.\n\nРемонт: 1 запчасть → +25% состояния. Исправный маяк расходует меньше топлива. Можно обменять 1 запчасть на 20 топлива.":phase==Phase.Won?$"Вы выдержали три ночи. Эвакуировано людей: {people}.\nПопробуйте спасти больше пассажиров в следующем прохождении.":phase==Phase.Lost?$"Спасено {saved} из необходимых {Quota}.\nПроведите корабли вокруг скал, а затем направьте в гавань. Танкер пополняет запас топлива прямо во время смены.":"Игра приостановлена.";
            GUI.Label(new Rect(x+24,y+80,570,185),body,text);
            if(paused) { if(GUI.Button(new Rect(x+24,y+300,570,50),"Продолжить",button)) paused=false; }
            else if(phase==Phase.Debrief)
            {
                GUI.enabled=parts>0;
                if(GUI.Button(new Rect(x+24,y+265,280,45),"Ремонт (+25%)",button)) { parts--; integrity=Mathf.Min(100,integrity+25); }
                if(GUI.Button(new Rect(x+316,y+265,280,45),"Топливо (+20)",button)) {parts--;fuel=Mathf.Min(150,fuel+20);}
                GUI.enabled=true;
                if(GUI.Button(new Rect(x+24,y+325,572,45),"Следующая ночь",button)) {Night++;BeginNight();}
            }
            else if(GUI.Button(new Rect(x+24,y+300,570,50),phase==Phase.Briefing?"Начать смену":"Заново",button))
            {if(phase==Phase.Briefing) BeginNight(); else Restart();}
        }
    }
}

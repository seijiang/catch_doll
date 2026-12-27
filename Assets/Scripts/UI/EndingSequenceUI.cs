using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CatchDoll.Audio;
using CatchDoll.World;

namespace CatchDoll.UI
{
    /// <summary>一次性片尾。相机、门缝光、手臂和对白共用一条不受游戏时速影响的时间轴。</summary>
    public sealed class EndingSequenceUI : MonoBehaviour
    {
        const float KeyAt = 2.55f, FlightAt = 3.55f, DoorAt = 4.9f, RoomAt = 6.65f;
        const float GunAt = 13.85f, RabbitAt = 16f, WelcomeAt = 16.36f, SurviveAt = 19.12f;
        const float CutAt = 21.65f, CardAt = 22.12f;
        public const float Total = 25.6f;
        public bool IsPlaying { get; private set; }
        public bool CanSkip => false;
        public float Elapsed { get; private set; }
        public string Phase { get; private set; } = "receipt";

        Camera eye;
        EntranceDoorController door;
        Vector3 origin, lockPoint;
        Quaternion facing;
        float initialFov;
        RectTransform root;
        TrialChamber chamber;
        TrialSidearm arm;
        TrialFoley foley;
        Image shade, white, black, glare, slit, narrator;
        readonly Image[] spills = new Image[2];
        RectTransform upperBar, lowerBar;
        CanvasGroup caption;
        TMP_Text dialogue, title;
        Action onFinished;
        bool doorOpened, appeared;
        readonly Image[] coins = new Image[60];
        RectTransform key;
        Image keyArt, keyShine;
        int ticks;

        static float Ease(float t, float a, float b) => Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a, b, t));
        static void Opacity(Graphic image, float amount) { var c=image.color; c.a=amount; image.color=c; }
        static Image Layer(Transform parent, string name, Color color, Sprite sprite = null)
        {
            var image = GalleryUI.Node(parent, name).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            GalleryUI.Stretch(image.rectTransform);
            return image;
        }
        static void Place(RectTransform rt, Vector2 center, float width, float height)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(.5f,.5f);
            rt.anchoredPosition = center; rt.sizeDelta = new Vector2(width,height);
        }

        public void Begin(Transform canvas, Action finished)
        {
            onFinished = finished;
            eye = GameBootstrap.Instance.firstPersonPlayer.PlayerCamera;
            origin = eye.transform.position;
            facing = eye.transform.rotation;
            initialFov = eye.fieldOfView;
            door = FindObjectOfType<EntranceDoorController>();
            lockPoint = door ? door.transform.TransformPoint(0,1.51f,.33f) : new Vector3(0,1.51f,-29.62f);
            root = GalleryUI.Node(canvas, "EndingSequence");
            GalleryUI.Stretch(root);
            shade = Layer(root, "Shade", new Color(.06f,.03f,.08f,0));
            shade.raycastTarget = true;
            Layer(root, "Vignette", new Color(.025f,.012f,.04f,.46f), GachaVisualStyle.Vignette);
            glare = Layer(root, "DoorRadiance", Color.white, GachaVisualStyle.Disc);
            slit = Layer(root, "DoorLight", Color.white);
            for (int i=0;i<spills.Length;i++)
                spills[i] = Layer(root,"EdgeLight",new Color(1f,.94f,.77f,0),GachaVisualStyle.Disc);
            for(int i=0;i<coins.Length;i++) coins[i]=Layer(root,"Coin_"+i,Color.white,GachaVisualStyle.Coin);
            key = GalleryUI.Node(root,"GateKey");
            keyShine = Layer(key,"KeyGlow",new Color(1,.84f,.32f),GachaVisualStyle.Disc);
            GalleryUI.Place(keyShine.rectTransform,-.4f,-.4f,1.4f,1.4f);
            keyArt = Layer(key,"Key",Color.white,GachaVisualStyle.KeyIcon);
            white = Layer(root,"Whiteout",Color.white);
            upperBar = Layer(root,"LetterboxTop",Color.black).rectTransform;
            lowerBar = Layer(root,"LetterboxBottom",Color.black).rectTransform;
            narrator = Layer(root,"TrialNarrator",Color.white,GachaVisualStyle.PlushDollIcon);
            narrator.preserveAspect = true;
            var back = Layer(root,"TrialCaption", new Color(.018f,.025f,.045f,.84f));
            GalleryUI.Place(back.rectTransform,.19f,.09f,.81f,.18f);
            caption = back.gameObject.AddComponent<CanvasGroup>();
            dialogue = GalleryUI.Text(back.transform,"TrialLine","",38,Color.white,TextAlignmentOptions.Center,false,false);
            dialogue.fontSizeMin=20; GalleryUI.Stretch(dialogue.rectTransform,12,0,12,0);
            black = Layer(root,"CutToBlack",Color.black);
            title = GalleryUI.Text(black.transform,"EndCard","敬请期待",58,new Color(.965f,.945f,.89f),TextAlignmentOptions.Center,false,false);
            GalleryUI.Place(title.rectTransform,.08f,.39f,.92f,.61f);
            title.fontSizeMin = 28;
            // 隔开两套布景，白场内切换相机位置，不改动原房间或自由模式的碰撞和状态。
            chamber = new GameObject("TrialChamber").AddComponent<TrialChamber>();
            chamber.transform.position = new Vector3(0,-150,0);
            chamber.Build(); chamber.gameObject.SetActive(false);
            arm = new GameObject("TrialSidearm").AddComponent<TrialSidearm>();
            arm.transform.SetParent(eye.transform,false);
            arm.Build(); arm.gameObject.SetActive(false);
            ProceduralAudioEngine.Instance?.SetMotorHum(0);
            foley = root.gameObject.AddComponent<TrialFoley>();
            foley.Begin(RoomAt, GunAt, CutAt);
            IsPlaying=true;
            Sample(0);
        }

        void Update()
        {
            if (!IsPlaying) return;
            Elapsed = Mathf.Min(Total,Elapsed + Mathf.Min(Time.unscaledDeltaTime,.1f));
            Sample(Elapsed);
            if (Elapsed < Total) return;
            IsPlaying=false;
            onFinished?.Invoke();
        }

        void Sample(float t)
        {
            foley.Sample(t);
            Phase = t<KeyAt?"gather":t<FlightAt?"key":t<DoorAt?"flight":t<6.1f?"door":t<RoomAt?"white":
                t<GunAt?"room":t<WelcomeAt?"armed":t<SurviveAt?"welcome":t<CutAt?"survive":t<CardAt?"cut":"card";
            float bars = .064f*Ease(t,0,.74f);
            GalleryUI.Place(upperBar,0,1-bars,1,1); GalleryUI.Place(lowerBar,0,0,1,bars);
            if(t<RoomAt) ThroughDoor(t);
            else if(t<CutAt) InChamber(t-RoomAt);
            Opacity(shade,.51f*Ease(t,0,.72f)*(1-Ease(t,3.5f,5.3f)));
            Opacity(white,Ease(t,5.55f,6.46f)*(1-Ease(t,RoomAt+.09f,RoomAt+1.83f)));
            bool talking = t>=RabbitAt && t<CutAt;
            if(narrator.gameObject.activeSelf!=talking) narrator.gameObject.SetActive(talking);
            if(caption.gameObject.activeSelf!=talking) caption.gameObject.SetActive(talking);
            if(talking) Rabbit(t);
            black.gameObject.SetActive(t>=CutAt);
            if(t>=CutAt){
                float k=Ease(t,CardAt,Total-.55f);
                title.characterSpacing=Mathf.Lerp(12,28,k);
                Opacity(title,Ease(t,CardAt,CardAt+.48f)*(1-Ease(t,Total-.98f,Total-.22f)));
            }
        }

        void ThroughDoor(float t)
        {
            // 先扭头，再对正；钥匙穿过视野时才加速推到门前。
            float approach=Ease(t,.45f,4.5f);
            Vector3 hold=lockPoint+new Vector3(.04f,.10f,2.95f);
            Vector3 pos=Vector3.Lerp(origin,hold,approach);
            float enter=Mathf.Pow(Mathf.InverseLerp(4.15f,6.65f,t),1.58f);
            pos=Vector3.Lerp(pos,lockPoint+new Vector3(0,.075f,.28f),enter);
            var rot=Quaternion.LookRotation(lockPoint+Vector3.up*.08f-pos);
            eye.transform.SetPositionAndRotation(pos,Quaternion.Slerp(facing,rot,Ease(t,0,2.32f)));
            eye.fieldOfView=Mathf.Lerp(initialFov,54f,Ease(t,.75f,4.8f))+10f*enter;
            var screen=eye.WorldToViewportPoint(lockPoint);
            var size=root.rect.size;
            var target=Vector2.Scale(new Vector2(screen.x-.5f,screen.y-.5f),size);
            if(t<DoorAt+.12f) Forge(t,target);
            else if(key.gameObject.activeSelf)key.gameObject.SetActive(false);
            if(t>=DoorAt && !doorOpened){doorOpened=true; if(door)door.Open();ProceduralAudioEngine.Instance?.PlayLatch();}
            float light=Ease(t,DoorAt,6.36f);
            float gap=door?Mathf.SmoothStep(0,1,door.OpenProgress):light;
            float height=size.y*1.1f;
            if(t>=DoorAt){
                float pixelsPerMetre=size.y/(2f*Mathf.Max(.2f,screen.z)*Mathf.Tan(eye.fieldOfView*Mathf.Deg2Rad*.5f));
                height=2.88f*pixelsPerMetre;
                float width=2.22f*gap*pixelsPerMetre;
                Place(slit.rectTransform,target,width,height);
                Place(glare.rectTransform,target,width+Mathf.Lerp(.16f,2.8f,light)*size.y,height*1.65f);
                for (int i=0;i<spills.Length;i++)
                {
                    Vector2 center=target+Vector2.right*((i-.5f)*width);
                    Place(spills[i].rectTransform,center,size.y*(.52f+light*.92f),height*2.15f);
                    Opacity(spills[i],.83f*Ease(t,DoorAt,DoorAt+.32f));
                }
            }
            Opacity(slit,Ease(t,DoorAt,DoorAt+.38f)); Opacity(glare,Ease(t,DoorAt,DoorAt+.62f));
        }

        // 金币落在钥匙环、柄和两枚齿上。最后一批停稳后才让实心钥匙接替轮廓。
        static Vector2 KeyPoint(int index)
        {
            if(index<30){
                float a=index*(Mathf.PI*2/30);
                return new Vector2(-.183f,.23f)+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*.17f;
            }
            if(index<50)return Vector2.Lerp(new Vector2(-.048f,.105f),new Vector2(.354f,-.245f),(index-30)/19f);
            var tooth=index<55?new Vector2(.22f,-.13f):new Vector2(.35f,-.24f);
            return tooth+new Vector2(-.083f,-.094f)*(index%5/4f);
        }
        void Forge(float t,Vector2 target)
        {
            float h=root.rect.height;
            float side=h*.357f;
            float solid=Ease(t,KeyAt-.15f,KeyAt+.24f);
            float fly=Ease(t,FlightAt,DoorAt-.14f);
            float turn=Ease(t,DoorAt-.27f,DoorAt+.06f);
            Vector2 mid=Vector2.up*(.025f*h);
            for(int i=0;i<coins.Length;i++){
                var coin=coins[i];
                float born=.06f+((i*37)%60)*.0205f;
                bool visible=t>=born && solid<1f;
                if(coin.gameObject.activeSelf!=visible)coin.gameObject.SetActive(visible);
                if(!visible)continue;
                float k=Ease(t,born,born+1.12f);
                float a=i*2.39996f + (1-k)*1.29f;
                Vector2 path=new Vector2(Mathf.Cos(a)*root.rect.width,Mathf.Sin(a)*h)*.65f;
                Vector2 end=KeyPoint(i)*side;
                float diameter=h*Mathf.Lerp(.047f+.009f*(i%4),.031f,k);
                Place(coin.rectTransform,mid+Vector2.Lerp(path,end,k),diameter*(1-(1-k)*.64f*Mathf.Abs(Mathf.Sin(i+t*6))),diameter);
                coin.rectTransform.localRotation=Quaternion.Euler(0,0,230f*(1-k));
                Opacity(coin,1-solid);
            }
            if(ticks<7 && t>.28f+ticks*.286f){ticks++;ProceduralAudioEngine.Instance?.PlayCoinTick();}
            float flare=Mathf.Exp(-Mathf.Abs(t-KeyAt)*5);
            float scale=(1+.18f*flare)*Mathf.Lerp(1,.235f,fly);
            Vector2 p=Vector2.Lerp(mid,target,fly)+new Vector2(.15f,.1f)*(h*Mathf.Sin(fly*Mathf.PI));
            Place(key,p,side*scale,side*scale);
            key.localRotation=Quaternion.Euler(0,0,Mathf.Sin(fly*Mathf.PI)*43f-turn*85f);
            float alpha=1-Ease(t,DoorAt-.02f,DoorAt+.12f);
            Opacity(keyArt,solid*alpha); Opacity(keyShine,(.38f*Ease(t,1.3f,2.32f)+.62f*flare)*alpha);
        }

        void InChamber(float s)
        {
            if(!chamber.gameObject.activeSelf){
                chamber.gameObject.SetActive(true); glare.enabled=slit.enabled=false;
                foreach (var spill in spills) spill.enabled=false;
                eye.nearClipPlane=.025f;
                eye.farClipPlane=24f;
            }
            chamber.Sample(s);
            Vector3 pos=new Vector3(.12f*Mathf.Sin(s*.64f),1.62f-.085f*Mathf.Sin(Mathf.PI*Ease(s,0,2.5f)),Mathf.Lerp(-2.72f,.18f,Ease(s,-.55f,3.75f)));
            // 先由左侧门移向正前方，再被侧后方关锁声吸引。停在最后一扇门前低头验枪。
            float yaw=-72+73*Ease(s,1.43f,3.27f)+84*Ease(s,3.25f,5.02f)+93*Ease(s,5.04f,7.24f);
            float pitch=4-8*Ease(s,0,2.4f)+5*Ease(s,3.8f,5.2f)+15*Ease(s,6.8f,7.88f)-17*Ease(s,8.04f,9.3f);
            float look=Ease(s,9.2f,10.1f);
            eye.fieldOfView=65+4*Ease(s,.6f,3.2f)-6*Ease(s,6.72f,8.9f)-3*look;
            eye.transform.SetPositionAndRotation(chamber.transform.position+pos,Quaternion.Euler(pitch,yaw+3*look,0));
            float held=s-(GunAt-RoomAt);
            if(held>=0){if(!arm.gameObject.activeSelf)arm.gameObject.SetActive(true);arm.Sample(held);}
        }

        void Rabbit(float t)
        {
            if(!appeared){appeared=true;ProceduralAudioEngine.Instance?.PlayBurst(4);}
            float age=t-RabbitAt;
            float pop=Ease(age,0,.28f), settle=Ease(age,.28f,.48f), lean=Ease(t,SurviveAt-.21f,SurviveAt+.46f);
            float h=root.rect.height;
            float side=h*(1.12f*pop-.12f*settle)*(.385f+.045f*lean);
            Place(narrator.rectTransform,new Vector2(-root.rect.width*(.168f-.046f*lean),h*(.054f-.72f*(1-pop)+Mathf.Sin(age*2.6f)*.009f)),side,side);
            narrator.rectTransform.localRotation=Quaternion.Euler(0,0,11*(1-settle)-6*lean+Mathf.Sin(age*1.8f)*1.5f);
            bool last=t>=SurviveAt;
            if(dialogue.text.Length==0 || (last && !secondLine)){
                secondLine=last;
                dialogue.GetComponent<LocalizedText>().SetSource(OpeningSequenceUI.Dialogue(false,last?"试着活下来吧":"欢迎来到新的试炼"));
            }
            caption.alpha=last?Ease(t,SurviveAt,SurviveAt+.14f):Ease(t,WelcomeAt,WelcomeAt+.14f)*(1-Ease(t,SurviveAt-.36f,SurviveAt-.18f));
        }
        bool secondLine;
    }
}

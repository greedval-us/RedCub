using RedCub.Application;
using RedCub.Domain;
using UnityEngine;
namespace RedCub.Presentation
{
    public sealed class GameFeedback:MonoBehaviour
    {
        private AudioSource source;private AudioClip move,merge,damage,combo;private IUserOptions options;
        public void Initialize(IUserOptions value)
        {options=value;source=gameObject.AddComponent<AudioSource>();source.playOnAwake=false;source.spatialBlend=0;source.volume=.20f;move=Tone(260,.05f);merge=Tone(660,.10f);damage=Tone(150,.09f);combo=Tone(880,.16f);}
        private static AudioClip Tone(float pitch,float duration)
        {const int rate=22050;int count=(int)(rate*duration);var data=new float[count];for(int i=0;i<count;i++){float t=(float)i/count;data[i]=Mathf.Sin(2*Mathf.PI*pitch*i/rate)*Mathf.Sin(Mathf.PI*t)*Mathf.Exp(-4*t)*.5f;}var clip=AudioClip.Create("RedCub original feedback",count,1,rate,false);clip.SetData(data,0);return clip;}
        public void Play(SessionTurn turn)
        {if(!options.Sound)return;bool merged=false;foreach(var e in turn.Movement.Events)merged|=e.Kind==TurnEventKind.Merge||e.Kind==TurnEventKind.CreateObstacle;source.PlayOneShot(turn.Movement.PairCount>1||turn.OrdersCompleted==2?combo:turn.Movement.Destroyed>0?damage:turn.Movement.PairCount>0||merged?merge:move);}
        public void Click(){if(options.Sound)source.PlayOneShot(move,.7f);}
        public void Preview(){if(options.Sound)source.PlayOneShot(merge);else source.Stop();}
        private void OnDestroy(){foreach(var clip in new[]{move,merge,damage,combo})if(clip!=null)Destroy(clip);}
    }
}

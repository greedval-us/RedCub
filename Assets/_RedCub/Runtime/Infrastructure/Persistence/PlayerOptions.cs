using System;
using RedCub.Application;
using UnityEngine;
namespace RedCub.Infrastructure
{
    public sealed class PlayerOptions:IUserOptions,IFlushableUserOptions
    {
        private const string Prefix="redcub.settings.";
        private bool learnedChanged;
        public event Action Changed;
        public bool Sound{get=>Read("sound",true);set=>Write("sound",value);}
        public bool ReducedMotion{get=>Read("reduced-motion",false);set=>Write("reduced-motion",value);}
        public string LastMode
        {
            get{var id=PlayerPrefs.GetString(Prefix+"endless.last-mode",FreeModes.Flow);return FreeModes.Contains(id)?id:FreeModes.Flow;}
            set{if(!FreeModes.Contains(value))throw new ArgumentException("Unsupported mode.");PlayerPrefs.SetString(Prefix+"endless.last-mode",value);PlayerPrefs.Save();}
        }
        public bool HasSeen(string key)=>Read("endless.learned."+key,false);
        public void MarkSeen(string key)
        {
            if(HasSeen(key))return;
            PlayerPrefs.SetInt(Prefix+"endless.learned."+key,1);
            learnedChanged=true;
            Changed?.Invoke();
        }
        public void Flush()
        {
            if(!learnedChanged)return;
            PlayerPrefs.Save();
            learnedChanged=false;
        }
        private static bool Read(string key,bool fallback)=>PlayerPrefs.GetInt(Prefix+key,fallback?1:0)!=0;
        private void Write(string key,bool value){PlayerPrefs.SetInt(Prefix+key,value?1:0);PlayerPrefs.Save();Changed?.Invoke();}
    }
}

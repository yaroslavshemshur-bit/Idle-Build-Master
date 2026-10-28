using System;
using System.Collections.Generic;
using System.Reflection;
using IBM.Application;
using IBM.Domain;
using IBM.Presentation;
using IBM.Presentation.UI;
using UnityEditor;
using UnityEngine;

namespace IBM.Editor.UI
{
    // Transient visual fixture. Never edits session state or saves; exiting Play restores the live adapter.
    public static class HeroScreenPreview
    {
        [MenuItem("IBM/UI/Preview Six Enemies (Play Mode)")]
        public static void SixEnemies()
        {
            if(!EditorApplication.isPlaying)throw new InvalidOperationException("Enter Play Mode first.");
            var root=UnityEngine.Object.FindFirstObjectByType<GameRoot>();root.enabled=false;
            var data=root.Session.ReadHeroScreen(root.Balance,1);
            var actors=new List<ActorData>();
            for(int i=0;i<7;i++)
            {
                var actor=new ActorState{InstanceId=(ulong)(100+i),IsHero=i==0,DefinitionId=new ContentId(i==0?"hero":new[]{"goblin","guard","archer"}[(i-1)%3]),Hp=GameNumber.FromInt64(i==0?560:180),MaxHp=GameNumber.FromInt64(i==0?560:280),Life=ActorLifeState.Alive};
                var effects=new List<EffectData>();if(i==1)effects.Add(new EffectData("P005.stun",1,.8));
                actors.Add(new ActorData(actor,i==1,.65f,effects));
            }
            typeof(HeroScreenData).GetProperty("Actors").SetValue(data,actors.AsReadOnly());
            typeof(HeroScreenData).GetProperty("PowerOffer").SetValue(data,Array.Empty<string>());
            var presenter=UnityEngine.Object.FindFirstObjectByType<HeroScreenPresenter>();presenter.view.dialog.SetActive(false);presenter.Bind(new PreviewPort(data));presenter.view.modes[0].onClick.Invoke();
        }
        public static void Size(int width,int height)
        {
            var asm=typeof(UnityEditor.Editor).Assembly;var type=asm.GetType("UnityEditor.GameViewSizes");
            var singleton=typeof(ScriptableSingleton<>).MakeGenericType(type);var sizes=singleton.GetProperty("instance").GetValue(null);
            var group=type.GetMethod("GetGroup").Invoke(sizes,new object[]{0});
            var size=Activator.CreateInstance(asm.GetType("UnityEditor.GameViewSize"),new object[]{Enum.ToObject(asm.GetType("UnityEditor.GameViewSizeType"),1),width,height,"Hero QA "+width+"x"+height});
            group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{size});
            int count=(int)group.GetType().GetMethod("GetTotalCount").Invoke(group,null);
            var window=EditorWindow.GetWindow(asm.GetType("UnityEditor.GameView"));window.GetType().GetProperty("selectedSizeIndex",BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance).SetValue(window,count-1);window.Focus();
        }
        sealed class PreviewPort:IHeroScreenPort
        {
            readonly HeroScreenData data;public PreviewPort(HeroScreenData value){data=value;}
            public HeroScreenData Read(int mode)=>data;
            public CommandResult Buy(PrimaryStatKind stat,long count)=>throw new InvalidOperationException("Visual fixture: purchases disabled.");
            public CommandResult AutoPush(bool value)=>throw new InvalidOperationException("Visual fixture: commands disabled.");
            public CommandResult Choose(string id)=>throw new InvalidOperationException("Visual fixture: commands disabled.");
        }
    }
}

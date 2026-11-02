#if UNITY_EDITOR || DEBUG
using System;
using System.IO;
using IBM.Application;
using UnityEngine;

namespace IBM.Presentation
{
    public sealed partial class GameRoot
    {
        bool developmentPanel;
        string grantAmount="500";
        string grantStatus="";

        string developmentLog;

        void StartDevelopmentLog()
        {
            try
            {
                string directory=Path.Combine(LocalSaveLocation.Resolve(UnityEngine.Application.persistentDataPath),"Diagnostics");
                Directory.CreateDirectory(directory);
                developmentLog=Path.Combine(directory,"development.log");
                UnityEngine.Application.logMessageReceived+=RecordDevelopmentEvent;
            }
            catch(IOException){developmentLog=null;}
            catch(UnauthorizedAccessException){developmentLog=null;}
        }

        void RecordDevelopmentEvent(string message,string stack,LogType type)
        {
            if(developmentLog==null || type==LogType.Log && !message.StartsWith("[IBM.",StringComparison.Ordinal))return;
            try
            {
                var file=new FileInfo(developmentLog);
                if(file.Exists && file.Length>=262144)
                {
                    string previous=developmentLog+".previous";
                    if(File.Exists(previous))File.Delete(previous);
                    File.Move(developmentLog,previous);
                }
                string detail=type==LogType.Exception || type==LogType.Error || type==LogType.Assert?"\n"+stack:"";
                File.AppendAllText(developmentLog,DateTime.UtcNow.ToString("O")+" "+type+" "+message+detail+Environment.NewLine);
            }
            catch(IOException){developmentLog=null;}
            catch(UnauthorizedAccessException){developmentLog=null;}
        }

        void OnDestroy()=>UnityEngine.Application.logMessageReceived-=RecordDevelopmentEvent;

        void OnGUI()
        {
            if(Event.current.type==EventType.KeyDown && Event.current.keyCode==KeyCode.F8)
            {
                developmentPanel=!developmentPanel;
                Event.current.Use();
            }
            if(!developmentPanel || Session==null)return;
            GUILayout.BeginArea(new Rect(12,12,250,185),GUI.skin.window);
            GUILayout.Label("Development · F8");
            grantAmount=GUILayout.TextField(grantAmount,18);
            GUI.enabled=long.TryParse(grantAmount,out long amount) && amount>0;
            if(GUILayout.Button("+ Кристаллы"))GrantDevelopmentCurrency(true,amount);
            if(GUILayout.Button("+ Опыт"))GrantDevelopmentCurrency(false,amount);
            GUI.enabled=true;
            GUILayout.Label(grantStatus);
            GUILayout.EndArea();
        }

        internal bool ShowDevelopmentPanel { get=>developmentPanel; set=>developmentPanel=value; }

        internal void GrantDevelopmentCurrency(bool crystals,long amount)
        {
            var result=Execute(new DevelopmentGrantCommand(Guid.NewGuid().ToString("N"),Session.ReadView().Revision,crystals,amount));
            grantStatus=result.Status==CommandStatus.Applied?"Начислено "+amount:result.Reason;
            Debug.Log("[IBM.Dev] grant "+(crystals?"crystals":"exp")+" "+amount+" "+result.Status);
        }
    }
}
#endif

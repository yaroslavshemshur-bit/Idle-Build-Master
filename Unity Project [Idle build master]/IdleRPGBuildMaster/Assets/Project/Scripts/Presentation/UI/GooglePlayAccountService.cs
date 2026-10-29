using System;
using UnityEngine;
#if UNITY_ANDROID && IBM_GOOGLE_PLAY_GAMES
using GooglePlayGames;
using GooglePlayGames.BasicApi;
#endif

namespace IBM.Presentation.UI
{
    public enum AccountConnectionState { NotConfigured,Checking,Disconnected,Connecting,Connected,Error,Unsupported }
    public sealed class AccountProfile
    {
        public readonly string Name;public readonly Texture2D Avatar;
        public AccountProfile(string name,Texture2D avatar){Name=name;Avatar=avatar;}
    }
    public interface IGameAccountService:IDisposable
    {
        AccountConnectionState State{get;} AccountProfile Profile{get;}
        event Action Changed;void Check();void Connect();
    }
    // Enable IBM_GOOGLE_PLAY_GAMES only after importing official PGS v2.3.0 and
    // configuring Android resources/signing in Play Console. No server tokens/cloud save.
    public sealed class GooglePlayAccountService:IGameAccountService
    {
        readonly bool configured;bool disposed,busy;
        public AccountConnectionState State{get;private set;}=AccountConnectionState.NotConfigured;
        public AccountProfile Profile{get;private set;}
        public event Action Changed;
        public GooglePlayAccountService(bool configured){this.configured=configured;}
        public void Check()=>Authenticate(false);
        public void Connect()=>Authenticate(true);
        public void RefreshProfile()
        {
#if UNITY_ANDROID && IBM_GOOGLE_PLAY_GAMES
            if(disposed||State!=AccountConnectionState.Connected)return;
            var user=PlayGamesPlatform.Instance.localUser;
            if(Profile==null||Profile.Name!=user.userName||Profile.Avatar!=user.image)
            {Profile=new AccountProfile(user.userName,user.image);Changed?.Invoke();}
#endif
        }
        void Set(AccountConnectionState state){if(disposed)return;State=state;Changed?.Invoke();}
        void Authenticate(bool manual)
        {
            if(disposed||busy)return;
            if(!configured){Set(AccountConnectionState.NotConfigured);return;}
            busy=true;
#if UNITY_ANDROID && IBM_GOOGLE_PLAY_GAMES
            Set(manual?AccountConnectionState.Connecting:AccountConnectionState.Checking);
            if(manual)PlayGamesPlatform.Instance.ManuallyAuthenticate(Complete);
            else PlayGamesPlatform.Instance.Authenticate(Complete);
#else
            busy=false;
            Set(AccountConnectionState.Unsupported);
#endif
        }
#if UNITY_ANDROID && IBM_GOOGLE_PLAY_GAMES
        void Complete(SignInStatus result)
        {
            busy=false;if(disposed)return;
            if(result==SignInStatus.Success&&PlayGamesPlatform.Instance.IsAuthenticated())
            {
                var user=PlayGamesPlatform.Instance.localUser;
                Profile=new AccountProfile(user.userName,user.image);
                Set(AccountConnectionState.Connected);
            }
            else{Profile=null;Set(result==SignInStatus.Canceled?AccountConnectionState.Disconnected:AccountConnectionState.Error);}
        }
#endif
        public void Dispose(){disposed=true;Changed=null;}
    }
}

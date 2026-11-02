try
{
    foreach(var a in System.AppDomain.CurrentDomain.GetAssemblies())
    {
        var t=a.GetType("IBM.Tests.EditMode.ThreeEnemyFormationTests");
        if(t!=null)return t.GetMethod("CaptureBaseline").Invoke(null,null);
    }
    return "Missing tests";
}
catch(System.Exception ex){return ex.ToString();}

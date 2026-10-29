using System;
using IBM.Application;
using IBM.Authoring;
using IBM.Domain;
using UnityEditor;
using UnityEngine;
namespace IBM.Editor.UI
{
    public static class ResetIntegrationAssets
    {
        const string Path="Assets/Project/Resources/ResetBalanceTuning.asset";
        [MenuItem("IBM/UI/Ensure Reset Integration Assets")]
        public static void Ensure()
        {
            var asset=AssetDatabase.LoadAssetAtPath<BalanceTuningAsset>(Path);
            if(asset!=null){ResetTuning.Compile(asset.Compile());return;}
            asset=ScriptableObject.CreateInstance<BalanceTuningAsset>();
            var so=new SerializedObject(asset);so.FindProperty("revision").stringValue="reset-v1";
            var list=so.FindProperty("parameters");list.arraySize=ResetRules.All.Count*3+7;int i=0;
            var source=ResetTuning.BaselineBalance();
            foreach(var d in ResetRules.All)foreach(string type in new[]{"price","ratio","cap"})Write(list,i++,"reset."+type+"."+d.Id,source);
            foreach(string key in new[]{"effect.exp","effect.regen","effect.retention.decay","effect.overkill.decay","effect.overkill.cap","effect.amplifier.decay","effect.amplifier.cap"})Write(list,i++,"reset."+key,source);
            so.ApplyModifiedPropertiesWithoutUndo();ResetTuning.Compile(asset.Compile());
            AssetDatabase.CreateAsset(asset,Path);AssetDatabase.SaveAssetIfDirty(asset);
        }
        static void Write(SerializedProperty list,int i,string key,BalanceCatalog source)
        {
            var row=list.GetArrayElementAtIndex(i);var number=source.Require(new ContentId(key),BalanceValueKind.Number).Number;
            row.FindPropertyRelative("id").stringValue=key;row.FindPropertyRelative("kind").enumValueIndex=(int)BalanceValueKind.Number;
            row.FindPropertyRelative("coefficient").stringValue=number.Coefficient.ToString(System.Globalization.CultureInfo.InvariantCulture);
            row.FindPropertyRelative("exponent").stringValue=number.Exponent.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}

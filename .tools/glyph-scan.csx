// 只读：扫描当前场景所有 HUD 文本（含隐藏的开始/暂停/商店/图鉴）字符是否在展示字体或其回退链中。
var seen=new System.Collections.Generic.HashSet<int>();
var missing=new System.Collections.Generic.HashSet<char>();
int textCount=0,charCount=0,missingTexts=0;
foreach(var hud in UnityEngine.Object.FindObjectsOfType<CatchDoll.UI.GameHUDController>(true)){
 foreach(var t in hud.GetComponentsInChildren<TMPro.TMP_Text>(true)){
  if(t==null||t.font==null)continue;
  if(!seen.Add(t.GetInstanceID()))continue;
  string s=t.GetParsedText();
  if(string.IsNullOrEmpty(s))continue;
  textCount++;
  bool bad=false;
  foreach(char c in s){
   if(char.IsWhiteSpace(c)||c=='\u200B')continue;
   charCount++;
   if(!t.font.HasCharacter(c,true,false)){missing.Add(c);bad=true;if(missing.Count>30)break;}
  }
  if(bad)missingTexts++;
 }
}
return "已扫描文本="+textCount+"，字符="+charCount+"，缺字文本="+missingTexts+"，缺失字符=["+string.Join("",missing)+"]";

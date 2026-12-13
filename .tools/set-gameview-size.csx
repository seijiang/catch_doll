int width=1920,height=1080;
var flags=System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.FlattenHierarchy;
var assembly=typeof(UnityEditor.Editor).Assembly;
var sizesType=assembly.GetType("UnityEditor.GameViewSizes");
var singleton=sizesType.GetProperty("instance",flags).GetValue(null,null);
var getGroup=sizesType.GetMethod("GetGroup",flags);
var groupType=getGroup.GetParameters()[0].ParameterType;
var group=getGroup.Invoke(singleton,new object[]{System.Enum.Parse(groupType,"Standalone")});
var sizeType=assembly.GetType("UnityEditor.GameViewSize");
var enumType=assembly.GetType("UnityEditor.GameViewSizeType");
var size=System.Activator.CreateInstance(sizeType,flags,null,new object[]{System.Enum.Parse(enumType,"FixedResolution"),width,height,"验收_"+width+"x"+height},null);
var gt=group.GetType();gt.GetMethod("AddCustomSize",flags).Invoke(group,new object[]{size});
int index=(int)gt.GetMethod("GetBuiltinCount",flags).Invoke(group,null)+(int)gt.GetMethod("GetCustomCount",flags).Invoke(group,null)-1;
var viewType=assembly.GetType("UnityEditor.GameView");var window=UnityEditor.EditorWindow.GetWindow(viewType);
if(!UnityEditor.SessionState.GetBool("CatchDoll_SizeSaved",false)){UnityEditor.SessionState.SetInt("CatchDoll_OriginalGameSize",(int)viewType.GetProperty("selectedSizeIndex",flags).GetValue(window,null));UnityEditor.SessionState.SetBool("CatchDoll_SizeSaved",true);}
viewType.GetProperty("selectedSizeIndex",flags).SetValue(window,index,null);window.Repaint();
return "已选择GameView "+width+"x"+height+"，下帧核对Screen.width/height。";

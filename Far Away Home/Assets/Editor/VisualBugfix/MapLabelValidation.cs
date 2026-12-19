using System.Collections.Generic;
using FarAwayHome.Gameplay;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace FarAwayHome.Editor.VisualBugfix
{
    public static class MapLabelValidation
    {
        [MenuItem("Tools/FAH Fix/4 Validate map label layout")]
        public static void Validate()
        {
            var viewport=new Rect(0,0,706,510);
            var occupied=new List<Rect>{new Rect(0,0,225,48)};
            var labels=new List<Rect>();
            foreach(var pin in new[]{(new Vector2(353,204),48f),(new Vector2(353,204),188f),(new Vector2(355,205),106f),(new Vector2(704,508),188f)})
            {
                if(!FieldTerminal.TryPlaceMapLabel(pin.Item1,pin.Item2,viewport,occupied,out var bounds))
                    throw new BuildFailedException("Map label test could not fit the fixture.");
                if(bounds.xMin<viewport.xMin||bounds.yMin<viewport.yMin||bounds.xMax>viewport.xMax||bounds.yMax>viewport.yMax||labels.Exists(label=>label.Overlaps(bounds)))
                    throw new BuildFailedException("Map label escaped the viewport or overlapped another label.");
                labels.Add(bounds);
            }
            Debug.Log("Map label validation passed: coincident player, objective and location pins; edge-clamped objective.");
        }
    }
}

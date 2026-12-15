using UnityEngine;

namespace LastLight
{
    public static class Visuals
    {
        public static GameObject Box(string name, Transform parent, Vector3 position, Vector3 scale, Color color)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(parent,false);
            obj.transform.localPosition = position;
            obj.transform.localScale = scale;
            Object.Destroy(obj.GetComponent<Collider>());
            var material = new Material(Shader.Find("Unlit/Color"));
            material.color = color;
            obj.GetComponent<Renderer>().material = material;
            return obj;
        }

        public static LineRenderer Line(string name, Transform parent, Color color, float width, params Vector3[] points)
        {
            var obj = new GameObject(name);
            obj.transform.SetParent(parent);
            var line = obj.AddComponent<LineRenderer>();
            line.material = new Material(Shader.Find("Sprites/Default"));
            line.startColor = line.endColor = color;
            line.startWidth = line.endWidth = width;
            line.positionCount = points.Length;
            line.SetPositions(points);
            return line;
        }
    }
}

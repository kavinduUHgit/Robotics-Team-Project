using System.Collections.Generic;
using DeskBuddy.World;
using UnityEngine;

namespace DeskBuddy.Training
{
    /// <summary>Randomisation, the colour pass (exposure, noise, blur) and the ID pass (boxes + visibility).</summary>
    public partial class SyntheticCapturer
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        const int IdMinBrightness = 20;   // of 255
        Renderer[] _all;
        RenderTexture _idRt;
        Texture2D _idRead;
        Color32[] _px;

        void Randomise()
        {
            _desk?.Shuffle(_rng);
            if (_lights != null)
            {
                _lights.Apply((LightingPreset)_rng.Next(4));
                if (_lights.sun != null) _lights.sun.intensity *= R(_s.sunFactor);
                if (_lights.lamp != null) _lights.lamp.enabled = _rng.NextDouble() < 0.4;
            }
            foreach (var t in _targets)
                foreach (var r in t.Renderers)
                {
                    if (r == null || r.sharedMaterial == null || !r.sharedMaterial.HasProperty(BaseColor)) continue;
                    Color.RGBToHSV(r.sharedMaterial.GetColor(BaseColor), out float h, out float s, out float v);
                    var mpb = new MaterialPropertyBlock();
                    mpb.SetColor(BaseColor, Color.HSVToRGB(h, s, Mathf.Clamp01(v + R(-_s.colourJitter, _s.colourJitter))));
                    r.SetPropertyBlock(mpb);
                    _blocks[r] = mpb;
                }
            foreach (var d in _distractors) if (d != null) Object.DestroyImmediate(d);
            _distractors.Clear();
            int n = _rng.Next(_s.distractors.x, _s.distractors.y + 1);
            for (int i = 0; i < n; i++)
            {
                var type = new[] { PrimitiveType.Cube, PrimitiveType.Sphere, PrimitiveType.Cylinder, PrimitiveType.Capsule }[_rng.Next(4)];
                var go = GameObject.CreatePrimitive(type);
                go.name = "_Distractor";
                go.hideFlags = HideFlags.HideAndDontSave;
                Object.DestroyImmediate(go.GetComponent<Collider>());
                float size = R(0.02f, 0.08f);
                go.transform.localScale = Vector3.one * size;
                go.transform.position = new Vector3(R(_deskMin.x, _deskMax.x), _deskY + size * 0.5f, R(_deskMin.y, _deskMax.y));
                go.transform.rotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
                var mpb = new MaterialPropertyBlock();
                mpb.SetColor(BaseColor, Color.HSVToRGB(R(0f, 1f), R(0.2f, 1f), R(0.2f, 1f)));
                go.GetComponent<Renderer>().SetPropertyBlock(mpb);
                _distractors.Add(go);
            }
            // Robot pose on the desk + neck pose = camera pose.
            var margin = 0.05f;
            var pos = new Vector3(R(_deskMin.x + margin, _deskMax.x - margin), _deskY + R(_s.camHeight), R(_deskMin.y + margin, _deskMax.y - margin));
            float yaw = R(0f, 360f), tilt = R(_s.tiltDeg);
            if (_targets.Count > 0 && _rng.NextDouble() < _s.aimShare)
            {
                // Most pictures look towards an object from a useful distance; the rest (walls, the user) are background.
                var target = _targets[_rng.Next(_targets.Count)].Renderers[0].bounds.center;
                for (int i = 0; i < 20; i++)
                {
                    float d = new Vector2(target.x - pos.x, target.z - pos.z).magnitude;
                    if (d >= _s.aimDistance.x && d <= _s.aimDistance.y) break;
                    pos.x = R(_deskMin.x + margin, _deskMax.x - margin);
                    pos.z = R(_deskMin.y + margin, _deskMax.y - margin);
                }
                yaw = Mathf.Atan2(target.x - pos.x, target.z - pos.z) * Mathf.Rad2Deg + R(-_s.aimJitterDeg, _s.aimJitterDeg);
                tilt = R(_s.tiltDeg.x, _s.aimMaxTiltDeg);
            }
            _cam.transform.SetPositionAndRotation(pos, Quaternion.Euler(-tilt, yaw, 0f));
            // The search skips objects with HideFlags.DontSave, so add the distractors: left out, they kept their own colours in
            // the ID pass and an orange ball was labelled "phone".
            var all = new List<Renderer>(Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude));
            foreach (var d in _distractors) all.Add(d.GetComponent<Renderer>());
            _all = all.ToArray();
        }

        byte[] RenderColour()
        {
            _cam.targetTexture = _rt;
            _cam.clearFlags = CameraClearFlags.Skybox;
            _cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _rt;
            _read.ReadPixels(new Rect(0, 0, _rt.width, _rt.height), 0, 0, false);
            RenderTexture.active = prev;
            _px = _read.GetPixels32();
            float gain = R(_s.exposure);
            int w = _rt.width, h = _rt.height;
            for (int i = 0; i < _px.Length; i++)
            {
                var c = _px[i];
                float nz = Gauss() * _s.noiseSigma * 255f;
                _px[i] = new Color32(B(c.r * gain + nz), B(c.g * gain + nz), B(c.b * gain + nz), 255);
            }
            int radius = Mathf.RoundToInt(R(_s.blurPx));
            if (radius > 0) BoxBlur(_px, w, h, radius);
            _read.SetPixels32(_px);
            _read.Apply(false);
            return _read.EncodeToJPG(_s.jpegQuality);
        }

        List<string> Label()
        {
            var lines = new List<string>();
            int w = _s.size.x, h = _s.size.y;
            if (_idRt == null)
            {
                _idRt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { antiAliasing = 1 };
                _idRead = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
            }
            var owner = new Dictionary<Renderer, Target>();
            foreach (var t in _targets) foreach (var r in t.Renderers) if (r != null) owner[r] = t;
            bool fog = RenderSettings.fog;
            RenderSettings.fog = false;
            _saved.Clear();
            var flatBlock = new MaterialPropertyBlock();
            foreach (var r in _all)
            {
                _saved[r] = r.sharedMaterials;
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = _flat;
                r.sharedMaterials = mats;
                flatBlock.SetColor(BaseColor, owner.TryGetValue(r, out var t) ? t.Id : Color.black);
                r.SetPropertyBlock(flatBlock);
            }
            try
            {
                var visible = new Dictionary<Target, RectInt>();
                var counts = Count(null, visible);
                foreach (var kv in counts)
                {
                    var t = kv.Key;
                    var box = visible[t];
                    if (box.width < _s.minBoxPx || box.height < _s.minBoxPx) continue;
                    var alone = Count(t, null);
                    int full = alone.TryGetValue(t, out int a) ? a : kv.Value;
                    if (full <= 0 || (float)kv.Value / full < _s.minVisible) continue;
                    // YOLO: class cx cy w h, normalised; ReadPixels rows start at the bottom.
                    float cx = (box.x + box.width * 0.5f) / w, cy = 1f - (box.y + box.height * 0.5f) / h;
                    lines.Add($"{t.ClassId} {cx:0.######} {cy:0.######} {(float)box.width / w:0.######} {(float)box.height / h:0.######}");
                }
            }
            finally
            {
                foreach (var kv in _saved)
                {
                    if (kv.Key == null) continue;
                    kv.Key.sharedMaterials = kv.Value;
                    kv.Key.forceRenderingOff = false;
                    kv.Key.SetPropertyBlock(_blocks.TryGetValue(kv.Key, out var b) ? b : null);
                }
                foreach (var d in _distractors) if (d != null) d.GetComponent<Renderer>().SetPropertyBlock(null);
                RenderSettings.fog = fog;
            }
            return lines;
        }

        /// <summary>ID render; pixel counts per target (and boxes when <paramref name="boxes"/> is given). <paramref name="only"/> renders one target alone.</summary>
        Dictionary<Target, int> Count(Target only, Dictionary<Target, RectInt> boxes)
        {
            foreach (var r in _all) if (r != null) r.forceRenderingOff = only != null && System.Array.IndexOf(only.Renderers, r) < 0;
            _cam.targetTexture = _idRt;
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = Color.black;
            _cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = _idRt;
            _idRead.ReadPixels(new Rect(0, 0, _idRt.width, _idRt.height), 0, 0, false);
            RenderTexture.active = prev;
            // Hue key (each channel to the nearest 0, ½, 1 of the brightest) → target.
            var byKey = new Target[27];
            foreach (var t in only != null ? new List<Target> { only } : _targets) byKey[HueKey(t.Id.linear)] = t;
            var n = new int[27];
            var x0 = new int[27]; var y0 = new int[27]; var x1 = new int[27]; var y1 = new int[27];
            int w = _idRt.width;
            var px = _idRead.GetPixelData<Color32>(0);   // no copy: this runs several times per picture
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                if (Mathf.Max(c.r, Mathf.Max(c.g, c.b)) < IdMinBrightness) continue;
                int k = HueKey(c);
                if (byKey[k] == null) continue;
                int x = i % w, y = i / w;
                if (n[k]++ == 0) { x0[k] = x1[k] = x; y0[k] = y1[k] = y; continue; }
                if (x < x0[k]) x0[k] = x;
                if (x > x1[k]) x1[k] = x;
                if (y > y1[k]) y1[k] = y;   // rows only go up
            }
            var res = new Dictionary<Target, int>();
            for (int k = 0; k < n.Length; k++)
            {
                if (n[k] == 0) continue;
                res[byKey[k]] = n[k];
                if (boxes != null) boxes[byKey[k]] = new RectInt(x0[k], y0[k], x1[k] - x0[k] + 1, y1[k] - y0[k] + 1);
            }
            return res;
        }

        static int HueKey(Color32 c)
        {
            int peak = Mathf.Max(1, Mathf.Max(c.r, Mathf.Max(c.g, c.b))), half = peak / 2;
            return (2 * c.r + half) / peak + 3 * ((2 * c.g + half) / peak) + 9 * ((2 * c.b + half) / peak);
        }

        static byte B(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(v), 0, 255);

        float Gauss()
        {
            double u1 = 1.0 - _rng.NextDouble(), u2 = _rng.NextDouble();
            return (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Cos(2.0 * System.Math.PI * u2));
        }

        static void BoxBlur(Color32[] px, int w, int h, int r)
        {
            var tmp = new Color32[px.Length];
            for (int pass = 0; pass < 2; pass++)
            {
                bool horiz = pass == 0;
                var src = horiz ? px : tmp;
                var dst = horiz ? tmp : px;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        int sr = 0, sg = 0, sb = 0, n = 0;
                        for (int k = -r; k <= r; k++)
                        {
                            int xx = horiz ? Mathf.Clamp(x + k, 0, w - 1) : x, yy = horiz ? y : Mathf.Clamp(y + k, 0, h - 1);
                            var c = src[yy * w + xx];
                            sr += c.r; sg += c.g; sb += c.b; n++;
                        }
                        dst[y * w + x] = new Color32((byte)(sr / n), (byte)(sg / n), (byte)(sb / n), 255);
                    }
            }
        }
    }
}

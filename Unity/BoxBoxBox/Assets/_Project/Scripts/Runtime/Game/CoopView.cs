using UnityEngine;
using UnityEngine.UI;

namespace BoxBoxBox
{
    // Only the guest's Unity camera is captured. No screen or desktop access.
    public static class CoopView
    {
        public const int Width = 800, Height = 450;

        public static void AddHUD(PlayerHands hands, Camera cam)
        {
            var src = Object.FindAnyObjectByType<PitHUD>();
            if (!src) return;
            var root = new GameObject("Guest HUD");
            root.SetActive(false);
            root.transform.SetParent(cam.transform, false);
            var hud = root.AddComponent<PitHUD>();
            hud.cam = cam;
            hud.hands = hands;
            hud.session = PitStopSession.I;
            hud.fontBlack = src.fontBlack;
            hud.fontBold = src.fontBold;
            hud.fontMedium = src.fontMedium;
            hud.carTopView = src.carTopView;
            root.SetActive(true);
            var canvas = root.GetComponentInChildren<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = cam.nearClipPlane + .01f;
            foreach (var child in root.GetComponentsInChildren<Transform>(true))
                child.gameObject.layer = MechanicLayers.GuestUI;
        }

        public static byte[] Capture(RenderTexture target, Texture2D frame)
        {
            var old = RenderTexture.active;
            try
            {
                RenderTexture.active = target;
                frame.ReadPixels(new Rect(0,0,Width,Height),0,0,false);
                return frame.EncodeToJPG(52);
            }
            finally { RenderTexture.active = old; }
        }

        // Reject other payloads and oversized image dimensions before decoding.
        public static bool ValidFrame(byte[] data)
        {
            if (data == null || data.Length < 16 || data.Length > 120000 || data[0]!=255 || data[1]!=216) return false;
            int i=2;
            while (i+9<data.Length && data[i]==255)
            {
                int tag=data[i+1], len=data[i+2]*256+data[i+3];
                if (len<2 || i+2+len>data.Length) return false;
                if (tag==192)
                    return data[i+5]*256+data[i+6]==Height && data[i+7]*256+data[i+8]==Width;
                if (tag!=219 && tag!=196 && (tag<224 || tag>239)) return false;
                i+=2+len;
            }
            return false;
        }
    }
}
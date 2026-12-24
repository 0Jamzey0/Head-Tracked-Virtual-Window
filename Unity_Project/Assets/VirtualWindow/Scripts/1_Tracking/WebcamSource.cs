using UnityEngine;

namespace VirtualWindow
{
    /// <summary>Reads pictures from the real webcam through Unity's WebCamTexture.</summary>
    public class WebcamSource : ICameraSource
    {
        readonly WebCamTexture texture;
        readonly CameraFrame frame = new CameraFrame();

        /// <summary>Some webcams deliver a mirrored picture, which would invert left and right.</summary>
        public bool flipHorizontal;

        public string Name { get; }
        public bool IsReady => texture != null && texture.isPlaying && texture.width > 16;

        public WebcamSource(int width = 640, int height = 480, int fps = 30)
        {
            if (WebCamTexture.devices.Length == 0) { Name = "no webcam found"; return; }
            Name = WebCamTexture.devices[0].name;
            texture = new WebCamTexture(Name, width, height, fps);
            texture.Play();
        }

        public bool TryGetFrame(double now, out CameraFrame result)
        {
            result = null;
            // WebCamTexture reports 16x16 until the camera has really started.
            if (!IsReady || !texture.didUpdateThisFrame) return false;

            int count = texture.width * texture.height;
            if (frame.pixels == null || frame.pixels.Length != count) frame.pixels = new Color32[count];
            texture.GetPixels32(frame.pixels);
            if (flipHorizontal)
                for (int y = 0; y < texture.height; y++) System.Array.Reverse(frame.pixels, y * texture.width, texture.width);
            frame.width = texture.width;
            frame.height = texture.height;
            frame.time = now;
            result = frame;
            return true;
        }

        public void Dispose()
        {
            if (texture == null) return;
            texture.Stop();
            Object.Destroy(texture);
        }
    }
}

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public static class KeyGreen
{
    // グリーンバック(#00B140系)透過ツール。左上の画素をキー色としてサンプリングし、
    // ①キー色に近い画素を透明化 ②縁のにじみを3周削る ③縁のdespill＋輪郭半透明化 ④余白トリミング
    public static void Process(string src, string dst)
    {
        using (var srcBmp = new Bitmap(src))
        using (var img = srcBmp.Clone(new Rectangle(0, 0, srcBmp.Width, srcBmp.Height), PixelFormat.Format32bppArgb))
        {
            int w = img.Width, h = img.Height;
            var rect = new Rectangle(0, 0, w, h);
            var data = img.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            int stride = data.Stride;
            int n = Math.Abs(stride) * h;
            byte[] px = new byte[n];
            Marshal.Copy(data.Scan0, px, 0, n);

            // キー色 = 四隅の平均（キャラが四隅にかかることはない前提）
            int kr = 0, kg = 0, kb = 0;
            int[][] corners = { new[]{5,5}, new[]{w-6,5}, new[]{5,h-6}, new[]{w-6,h-6} };
            foreach (var c in corners)
            {
                int ci = c[1] * stride + c[0] * 4;
                kb += px[ci]; kg += px[ci + 1]; kr += px[ci + 2];
            }
            kr /= 4; kg /= 4; kb /= 4;

            // ① キー色に近い画素を透明化（距離65）＋純グリーン条件の保険
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * stride + x * 4;
                    int b = px[i], g = px[i + 1], r = px[i + 2];
                    int dr = r - kr, dg = g - kg, db = b - kb;
                    bool nearKey = (dr * dr + dg * dg + db * db) < 65 * 65;
                    bool pureGreen = (r < 50 && g > 120 && b < 110 && g - b > 40);
                    if (nearKey || pureGreen) px[i + 3] = 0;
                }
            }

            // ② にじみ削り3周（透明に隣接する強めの緑画素を削る）
            for (int round = 0; round < 3; round++)
            {
                byte[] alpha = new byte[w * h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) alpha[y * w + x] = px[y * stride + x * 4 + 3];
                for (int y = 1; y < h - 1; y++)
                {
                    for (int x = 1; x < w - 1; x++)
                    {
                        int i = y * stride + x * 4;
                        if (px[i + 3] == 0) continue;
                        if (alpha[(y - 1) * w + x] != 0 && alpha[(y + 1) * w + x] != 0 &&
                            alpha[y * w + x - 1] != 0 && alpha[y * w + x + 1] != 0) continue;
                        int b = px[i], g = px[i + 1], r = px[i + 2];
                        if (g > r + 25 && g > b + 25 && r < 90) px[i + 3] = 0;
                    }
                }
            }

            // ③ 縁のdespill（緑かぶり除去）＋輪郭1pxを半透明化
            {
                byte[] alpha = new byte[w * h];
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) alpha[y * w + x] = px[y * stride + x * 4 + 3];
                for (int y = 1; y < h - 1; y++)
                {
                    for (int x = 1; x < w - 1; x++)
                    {
                        int i = y * stride + x * 4;
                        if (px[i + 3] == 0) continue;
                        bool nearT = alpha[(y - 1) * w + x] == 0 || alpha[(y + 1) * w + x] == 0 ||
                                     alpha[y * w + x - 1] == 0 || alpha[y * w + x + 1] == 0;
                        if (!nearT) continue;
                        byte b = px[i], g = px[i + 1], r = px[i + 2];
                        byte mx = Math.Max(r, b);
                        if (g > mx) px[i + 1] = mx;
                        px[i + 3] = 180;
                    }
                }
            }

            Marshal.Copy(px, 0, data.Scan0, n);
            img.UnlockBits(data);

            // ④ 不透明部分の外接矩形でトリミング（余白6px）
            int minX = w, minY = h, maxX = -1, maxY = -1;
            var d2 = img.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            byte[] p2 = new byte[n];
            Marshal.Copy(d2.Scan0, p2, 0, n);
            img.UnlockBits(d2);
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    if (p2[y * stride + x * 4 + 3] > 0)
                    {
                        if (x < minX) minX = x;
                        if (x > maxX) maxX = x;
                        if (y < minY) minY = y;
                        if (y > maxY) maxY = y;
                    }
            if (maxX < 0) { img.Save(dst, ImageFormat.Png); return; }
            int pad = 6;
            minX = Math.Max(0, minX - pad); minY = Math.Max(0, minY - pad);
            maxX = Math.Min(w - 1, maxX + pad); maxY = Math.Min(h - 1, maxY + pad);
            using (var crop = img.Clone(new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1), PixelFormat.Format32bppArgb))
            {
                crop.Save(dst, ImageFormat.Png);
            }
        }
    }
}

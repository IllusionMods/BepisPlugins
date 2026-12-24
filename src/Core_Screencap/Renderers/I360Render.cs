using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using UnityEngine;
using UnityEngine.Rendering;

namespace Screencap
{
    /// <summary>
    /// Code ported from https://github.com/yasirkula/Unity360ScreenshotCapture/
    /// </summary>
    internal static class I360Render
    {
        private static Material _flipMaterial;

        private static int _paddingX;
        private static int _cameraRotationMatrixID;
        private static int _is180ID;
        private static Harmony _hi;

        private static void Init()
        {
            if (_flipMaterial != null) return;

            _flipMaterial = new Material(Shader.Find("Hidden/BlitCopy"));
            _flipMaterial.hideFlags = HideFlags.HideAndDontSave;
            _paddingX = Shader.PropertyToID("_PaddingX");
            _cameraRotationMatrixID = Shader.PropertyToID("_CameraRotationMatrix");
            _is180ID = Shader.PropertyToID("_is180");

            if (_hi == null)
                _hi = Harmony.CreateAndPatchAll(typeof(I360Render), nameof(I360Render));
        }

        // Fix mirrors messing up the capture by blindly inverting culling
        [HarmonyTranspiler, HarmonyPatch(typeof(MirrorReflection), nameof(MirrorReflection.OnWillRenderObject))]
        private static IEnumerable<CodeInstruction> MirrorReflectionTpl(IEnumerable<CodeInstruction> instructions)
        {
            var prop = typeof(GL).GetProperty(nameof(GL.invertCulling), AccessTools.all);
            if (prop == null)
                ScreenshotManager.Logger.LogError("Failed to find GL.invertCulling " + new StackTrace());

            foreach (var codeInstruction in instructions)
            {
                if (prop != null && codeInstruction.operand is MethodInfo m && m.Name == "SetRevertBackfacing")
                {
                    // Get rid of the method parameter
                    yield return new CodeInstruction(OpCodes.Pop);
                    // Get current value
                    yield return new CodeInstruction(OpCodes.Call, prop.GetGetMethod());
                    // Invert it
                    yield return new CodeInstruction(OpCodes.Ldc_I4_0);
                    yield return new CodeInstruction(OpCodes.Ceq);
                    // Set the inverted value
                    yield return new CodeInstruction(OpCodes.Call, prop.GetSetMethod());
                }
                else
                {
                    yield return codeInstruction;
                }
            }
        }

        public static RenderTexture CaptureTex(int width = 1024, Camera renderCam = null, bool faceCameraDirection = true, bool is180 = false, int multisamplingGridSize = 1, Vector2 jitter = default)
        {
            Init();

            if (renderCam == null)
            {
                renderCam = Camera.main;
                if (renderCam == null)
                    throw new Exception("No camera detected");
            }

            if (multisamplingGridSize > 1 && !ScreenshotManager.UseLegacy360Capture.Value)
            {
                var size = Mathf.Min(Mathf.NextPowerOfTwo(width), 16384);
                var outWidth = is180 ? size / 2 : size;
                var outHeight = size / 2;
                return BundleLoader.DoMultisampling(outWidth, outHeight, multisamplingGridSize, offset => CaptureTex(width, renderCam, faceCameraDirection, is180, 1, offset));
            }

            var disableTypes = new[]
            {
                typeof(UnityStandardAssets.ImageEffects.VignetteAndChromaticAberration),
                typeof(UnityStandardAssets.ImageEffects.DepthOfField)
            };
            var disabled = renderCam.gameObject.GetComponents<Behaviour>().Where(x => x.enabled && disableTypes.Contains(x.GetType())).ToArray();
            foreach (var comp in disabled) comp.enabled = false;

            RenderTexture camTarget = renderCam.targetTexture;

            int cubemapSize = Mathf.Min(Mathf.NextPowerOfTwo(width), 16384);
            RenderTexture cubemap = null, equirectangularTexture = null;
            try
            {
                cubemap = RenderTexture.GetTemporary(cubemapSize, cubemapSize, 0, RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.Default, 1);
                cubemap.dimension = UnityEngine.Rendering.TextureDimension.Cube;
                if (is180)
                {
                    equirectangularTexture = RenderTexture.GetTemporary(cubemapSize / 2, cubemapSize / 2, 0,
                        RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 1);
                }
                else
                {
                    equirectangularTexture = RenderTexture.GetTemporary(cubemapSize, cubemapSize / 2, 0,
                        RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 1);
                }

                equirectangularTexture.dimension = UnityEngine.Rendering.TextureDimension.Tex2D;

                if (ScreenshotManager.UseLegacy360Capture.Value)
                {
                    if (!renderCam.RenderToCubemap(cubemap))
                        throw new Exception("Rendering to cubemap is not supported on the current camera");
                }
                else
                {
                    RenderCubemapFaces(renderCam, cubemap, cubemapSize, jitter);
                }

                BundleLoader.MatEquirectangularConverter.SetFloat(_paddingX,
                    faceCameraDirection ? (renderCam.transform.eulerAngles.y / 360f) : 0f);

                if (faceCameraDirection && is180)
                {
                    // Apply camera rotation so the 180° screenshot follows the camera direction.
                    // Could also apply to 360° mode.
                    BundleLoader.MatEquirectangularConverter.SetMatrix(_cameraRotationMatrixID,
                        renderCam.transform.localToWorldMatrix);
                }

                BundleLoader.MatEquirectangularConverter.SetInt(_is180ID, is180 ? 1 : 0);
                Graphics.Blit(cubemap, equirectangularTexture, BundleLoader.MatEquirectangularConverter);

                if (ScreenshotManager.UseLegacy360Capture.Value)
                    return equirectangularTexture;

                var opaqueTexture = RenderTexture.GetTemporary(equirectangularTexture.width, equirectangularTexture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 1);
                Graphics.Blit(equirectangularTexture, opaqueTexture, BundleLoader.MatOpaque);
                RenderTexture.ReleaseTemporary(equirectangularTexture);

                return opaqueTexture;
            }
            catch
            {
                if (equirectangularTexture != null)
                    RenderTexture.ReleaseTemporary(equirectangularTexture);
                throw;
            }
            finally
            {
                renderCam.targetTexture = camTarget;

                if (cubemap != null)
                    RenderTexture.ReleaseTemporary(cubemap);

                foreach (var comp in disabled) comp.enabled = true;
            }
        }

        private static readonly Vector3[] FaceDirections = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        private static readonly Vector3[] FaceUpVectors = { Vector3.up, Vector3.up, Vector3.back, Vector3.forward, Vector3.up, Vector3.up };

        /// Extra area rendered on each side of a cubemap face, as a fraction of the face size.
        /// Screen effects like bloom only know what is inside of the rendered image, so without this they get cut off at the face edges and leave visible seams.
        private const float FaceMargin = 1f / 8f;

        /// Renders the cubemap one face at a time instead of using Camera.RenderToCubemap.
        /// RenderToCubemap renders a single stream and drops transparent-queue objects, which loses placed items.
        private static void RenderCubemapFaces(Camera renderCam, RenderTexture cubemap, int faceSize, Vector2 jitter)
        {
            var margin = Mathf.Clamp((SystemInfo.maxTextureSize - faceSize) / 2, 0, Mathf.RoundToInt(faceSize * FaceMargin));
            var renderSize = faceSize + margin * 2;
            var faceArea = new Rect((float)margin / renderSize, (float)margin / renderSize, (float)faceSize / renderSize, (float)faceSize / renderSize);

            var faceTarget = RenderTexture.GetTemporary(renderSize, renderSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 1);
            var flipped = RenderTexture.GetTemporary(faceSize, faceSize, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 1);
            var flippedId = new RenderTargetIdentifier(flipped);
            var cubemapId = new RenderTargetIdentifier(cubemap);
            var rotation = renderCam.transform.rotation;
            var fov = renderCam.fieldOfView;
            var aspect = renderCam.aspect;
            var rect = renderCam.rect;
            var targetTexture = renderCam.targetTexture;
            var stereoEye = renderCam.stereoTargetEye;
            try
            {
                renderCam.stereoTargetEye = StereoTargetEyeMask.None;
                // 90 degrees for the face itself, plus the margins
                renderCam.fieldOfView = 2f * Mathf.Atan((float)renderSize / faceSize) * Mathf.Rad2Deg;
                renderCam.aspect = 1f;
                renderCam.rect = new Rect(0f, 0f, 1f, 1f);
                // Jitter is in equirectangular output pixels, one of which spans 4 cubemap face pixels (360 degrees over faceSize vs 90 degrees over faceSize)
                var faceJitter = jitter * 4f;
                for (int i = 0; i < 6; i++)
                {
                    renderCam.transform.rotation = Quaternion.LookRotation(FaceDirections[i], FaceUpVectors[i]);
                    renderCam.targetTexture = faceTarget;
                    BundleLoader.RenderWithJitter(renderCam, faceJitter, renderSize, renderSize, renderCam.Render);
                    renderCam.targetTexture = targetTexture;

                    Graphics.SetRenderTarget(flipped);
                    GL.Clear(true, true, new Color(0f, 0f, 0f, 0f));
                    GL.PushMatrix();
                    GL.LoadPixelMatrix(0f, faceSize, faceSize, 0f);
                    Graphics.DrawTexture(new Rect(0f, faceSize, faceSize, -faceSize), faceTarget, faceArea, 0, 0, 0, 0, _flipMaterial);
                    GL.PopMatrix();

                    var cmd = new CommandBuffer();
                    cmd.SetRenderTarget(cubemapId, 0, (CubemapFace)i);
                    cmd.CopyTexture(flippedId, 0, 0, cubemapId, i, 0);
                    Graphics.ExecuteCommandBuffer(cmd);
                    cmd.Release();
                }
            }
            finally
            {
                renderCam.transform.rotation = rotation;
                renderCam.fieldOfView = fov;
                renderCam.aspect = aspect;
                renderCam.rect = rect;
                renderCam.targetTexture = targetTexture;
                renderCam.stereoTargetEye = stereoEye;
                RenderTexture.ReleaseTemporary(faceTarget);
                RenderTexture.ReleaseTemporary(flipped);
            }
        }

        #region XMP Injection
        private const string XMP_NAMESPACE_JPEG = "http://ns.adobe.com/xap/1.0/";
        private const string XMP_CONTENT_TO_FORMAT_JPEG = "<x:xmpmeta xmlns:x=\"adobe:ns:meta/\" x:xmptk=\"Adobe XMP Core 5.1.0-jc003\"> <rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\"> <rdf:Description rdf:about=\"\" xmlns:GPano=\"http://ns.google.com/photos/1.0/panorama/\" GPano:UsePanoramaViewer=\"True\" GPano:CaptureSoftware=\"Unity3D\" GPano:StitchingSoftware=\"Unity3D\" GPano:ProjectionType=\"equirectangular\" GPano:PoseHeadingDegrees=\"180.0\" GPano:InitialViewHeadingDegrees=\"0.0\" GPano:InitialViewPitchDegrees=\"0.0\" GPano:InitialViewRollDegrees=\"0.0\" GPano:InitialHorizontalFOVDegrees=\"{0}\" GPano:CroppedAreaLeftPixels=\"0\" GPano:CroppedAreaTopPixels=\"0\" GPano:CroppedAreaImageWidthPixels=\"{1}\" GPano:CroppedAreaImageHeightPixels=\"{2}\" GPano:FullPanoWidthPixels=\"{1}\" GPano:FullPanoHeightPixels=\"{2}\"/></rdf:RDF></x:xmpmeta>";
        private const string XMP_CONTENT_TO_FORMAT_PNG = "XML:com.adobe.xmp\0\0\0\0\0<?xpacket begin=\"ï»¿\" id=\"W5M0MpCehiHzreSzNTczkc9d\"?><x:xmpmeta xmlns:x=\"adobe:ns:meta/\" x:xmptk=\"Adobe XMP Core 5.1.0-jc003\"> <rdf:RDF xmlns:rdf=\"http://www.w3.org/1999/02/22-rdf-syntax-ns#\"> <rdf:Description rdf:about=\"\" xmlns:GPano=\"http://ns.google.com/photos/1.0/panorama/\" xmlns:xmp=\"http://ns.adobe.com/xap/1.0/\" xmlns:dc=\"http://purl.org/dc/elements/1.1/\" xmlns:xmpMM=\"http://ns.adobe.com/xap/1.0/mm/\" xmlns:stEvt=\"http://ns.adobe.com/xap/1.0/sType/ResourceEvent#\" xmlns:tiff=\"http://ns.adobe.com/tiff/1.0/\" xmlns:exif=\"http://ns.adobe.com/exif/1.0/\"> <GPano:UsePanoramaViewer>True</GPano:UsePanoramaViewer> <GPano:CaptureSoftware>Unity3D</GPano:CaptureSoftware> <GPano:StitchingSoftware>Unity3D</GPano:StitchingSoftware> <GPano:ProjectionType>equirectangular</GPano:ProjectionType> <GPano:PoseHeadingDegrees>180.0</GPano:PoseHeadingDegrees> <GPano:InitialViewHeadingDegrees>0.0</GPano:InitialViewHeadingDegrees> <GPano:InitialViewPitchDegrees>0.0</GPano:InitialViewPitchDegrees> <GPano:InitialViewRollDegrees>0.0</GPano:InitialViewRollDegrees> <GPano:InitialHorizontalFOVDegrees>{0}</GPano:InitialHorizontalFOVDegrees> <GPano:CroppedAreaLeftPixels>0</GPano:CroppedAreaLeftPixels> <GPano:CroppedAreaTopPixels>0</GPano:CroppedAreaTopPixels> <GPano:CroppedAreaImageWidthPixels>{1}</GPano:CroppedAreaImageWidthPixels> <GPano:CroppedAreaImageHeightPixels>{2}</GPano:CroppedAreaImageHeightPixels> <GPano:FullPanoWidthPixels>{1}</GPano:FullPanoWidthPixels> <GPano:FullPanoHeightPixels>{2}</GPano:FullPanoHeightPixels> <tiff:Orientation>1</tiff:Orientation> <exif:PixelXDimension>{1}</exif:PixelXDimension> <exif:PixelYDimension>{2}</exif:PixelYDimension> </rdf:Description></rdf:RDF></x:xmpmeta><?xpacket end=\"w\"?>";
        private static uint[] CRC_TABLE_PNG;

        public static byte[] InsertXMPIntoTexture2D_JPEG(byte[] fileBytes, int imageWidth, int imageHeight) => DoTheHardWork_JPEG(fileBytes, imageWidth, imageHeight);

        public static byte[] InsertXMPIntoTexture2D_PNG(byte[] fileBytes, int imageWidth, int imageHeight) => DoTheHardWork_PNG(fileBytes, imageWidth, imageHeight);

        #region JPEG Encoding
        private static byte[] DoTheHardWork_JPEG(byte[] fileBytes, int imageWidth, int imageHeight)
        {
            int xmpIndex = 0, xmpContentSize = 0;
            while (!SearchChunkForXMP_JPEG(fileBytes, ref xmpIndex, ref xmpContentSize))
            {
                if (xmpIndex == -1)
                    break;
            }

            int copyBytesUntil, copyBytesFrom;
            if (xmpIndex == -1)
            {
                copyBytesUntil = copyBytesFrom = FindIndexToInsertXMPCode_JPEG(fileBytes);
            }
            else
            {
                copyBytesUntil = xmpIndex;
                copyBytesFrom = xmpIndex + 2 + xmpContentSize;
            }

            string xmpContent = string.Concat(XMP_NAMESPACE_JPEG, "\0", string.Format(XMP_CONTENT_TO_FORMAT_JPEG, 75f.ToString("F1"), imageWidth, imageHeight));
            int xmpLength = xmpContent.Length + 2;
            xmpContent = string.Concat((char)0xFF, (char)0xE1, (char)(xmpLength / 256), (char)(xmpLength % 256), xmpContent);

            byte[] result = new byte[copyBytesUntil + xmpContent.Length + (fileBytes.Length - copyBytesFrom)];

            Array.Copy(fileBytes, 0, result, 0, copyBytesUntil);

            for (int i = 0; i < xmpContent.Length; i++)
            {
                result[copyBytesUntil + i] = (byte)xmpContent[i];
            }

            Array.Copy(fileBytes, copyBytesFrom, result, copyBytesUntil + xmpContent.Length, fileBytes.Length - copyBytesFrom);

            return result;
        }

        private static bool CheckBytesForXMPNamespace_JPEG(byte[] bytes, int startIndex)
        {
            for (int i = 0; i < XMP_NAMESPACE_JPEG.Length; i++)
            {
                if (bytes[startIndex + i] != XMP_NAMESPACE_JPEG[i])
                    return false;
            }

            return true;
        }

        private static bool SearchChunkForXMP_JPEG(byte[] bytes, ref int startIndex, ref int chunkSize)
        {
            if (startIndex + 4 < bytes.Length)
            {
                //Debug.Log( startIndex + " " + System.Convert.ToByte( bytes[startIndex] ).ToString( "x2" ) + " " + System.Convert.ToByte( bytes[startIndex+1] ).ToString( "x2" ) + " " +
                //           System.Convert.ToByte( bytes[startIndex+2] ).ToString( "x2" ) + " " + System.Convert.ToByte( bytes[startIndex+3] ).ToString( "x2" ) );

                if (bytes[startIndex] == 0xFF)
                {
                    var secondByte = bytes[startIndex + 1];
                    if (secondByte == 0xDA)
                    {
                        startIndex = -1;
                        return false;
                    }

                    if (secondByte == 0x01 || (secondByte >= 0xD0 && secondByte <= 0xD9))
                    {
                        startIndex += 2;
                        return false;
                    }

                    chunkSize = bytes[startIndex + 2] * 256 + bytes[startIndex + 3];

                    if (secondByte == 0xE1 && chunkSize >= 31 && CheckBytesForXMPNamespace_JPEG(bytes, startIndex + 4))
                        return true;

                    startIndex = startIndex + 2 + chunkSize;
                }
            }

            return false;
        }

        private static int FindIndexToInsertXMPCode_JPEG(byte[] bytes)
        {
            int chunkSize = bytes[4] * 256 + bytes[5];
            return chunkSize + 4;
        }
        #endregion

        #region PNG Encoding
        private static byte[] DoTheHardWork_PNG(byte[] fileBytes, int imageWidth, int imageHeight)
        {
            string xmpContent = "iTXt" + string.Format(XMP_CONTENT_TO_FORMAT_PNG, 75f.ToString("F1"), imageWidth, imageHeight);
            int copyBytesUntil = 33;
            int xmpLength = xmpContent.Length - 4; // minus iTXt
            string xmpCRC = CalculateCRC_PNG(xmpContent);
            xmpContent = string.Concat((char)(xmpLength >> 24), (char)(xmpLength >> 16), (char)(xmpLength >> 8), (char)(xmpLength),
                xmpContent, xmpCRC);

            byte[] result = new byte[fileBytes.Length + xmpContent.Length];

            Array.Copy(fileBytes, 0, result, 0, copyBytesUntil);

            for (int i = 0; i < xmpContent.Length; i++)
            {
                result[copyBytesUntil + i] = (byte)xmpContent[i];
            }

            Array.Copy(fileBytes, copyBytesUntil, result, copyBytesUntil + xmpContent.Length, fileBytes.Length - copyBytesUntil);

            return result;
        }

        // Source: https://github.com/damieng/DamienGKit/blob/master/CSharp/DamienG.Library/Security/Cryptography/Crc32.cs
        private static string CalculateCRC_PNG(string xmpContent)
        {
            if (CRC_TABLE_PNG == null)
                CalculateCRCTable_PNG();

            uint crc = ~UpdateCRC_PNG(xmpContent);
            byte[] crcBytes = CalculateCRCBytes_PNG(crc);

            return string.Concat((char)crcBytes[0], (char)crcBytes[1], (char)crcBytes[2], (char)crcBytes[3]);
        }

        private static uint UpdateCRC_PNG(string xmpContent)
        {
            uint c = 0xFFFFFFFF;
            for (int i = 0; i < xmpContent.Length; i++)
            {
                c = (c >> 8) ^ CRC_TABLE_PNG[xmpContent[i] ^ c & 0xFF];
            }

            return c;
        }

        private static void CalculateCRCTable_PNG()
        {
            CRC_TABLE_PNG = new uint[256];
            for (uint i = 0; i < 256; i++)
            {
                uint c = i;
                for (int j = 0; j < 8; j++)
                {
                    if ((c & 1) == 1)
                        c = (c >> 1) ^ 0xEDB88320;
                    else
                        c = (c >> 1);
                }

                CRC_TABLE_PNG[i] = c;
            }
        }

        private static byte[] CalculateCRCBytes_PNG(uint crc)
        {
            var result = BitConverter.GetBytes(crc);

            if (BitConverter.IsLittleEndian)
                Array.Reverse(result);

            return result;
        }
        #endregion
        #endregion
    }
}
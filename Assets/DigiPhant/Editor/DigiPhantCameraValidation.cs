using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DigiPhant.Editor
{
    public static class DigiPhantCameraValidation
    {
        [MenuItem("DigiPhant/Validate Camera Connection")]
        public static void Run()
        {
            var test = new GameObject("Camera connection validation");
            var image = new Texture2D(8, 8);
            try
            {
                void Check(bool pass, string detail) { if (!pass) throw new InvalidOperationException(detail); }
                var controller = test.AddComponent<DigiPhantController>();
                var preview = test.AddComponent<DigiPhantCameraPreview>();
                Check(preview.State == DigiPhantCameraState.Disconnected, "Manual mode must start disconnected");
                byte[] jpeg = image.EncodeToJPG();
                var atlas = Resources.Load<Texture2D>("SojuphantCalibrationPoses");
                Check(atlas && Mathf.Abs(atlas.width / (float)atlas.height - 3) < .01f, atlas ? $"Unexpected calibration atlas size {atlas.width}×{atlas.height}" : "Calibration pose atlas missing");
                byte[] Chunk(int sequence, int part, int start, int count)
                {
                    var datagram = new byte[12 + count];
                    datagram[0] = (byte)'S'; datagram[1] = (byte)'J';
                    datagram[2] = (byte)'P'; datagram[3] = (byte)'1';
                    datagram[7] = (byte)sequence; datagram[9] = (byte)part; datagram[11] = 2;
                    Buffer.BlockCopy(jpeg, start, datagram, 12, count);
                    return datagram;
                }
                int half = jpeg.Length / 2;
                Check(preview.ReadPreviewDatagram(Chunk(1, 0, 0, half)) == null, "Partial JPEG was displayed");
                Check(preview.ReadPreviewDatagram(Chunk(2, 1, half, jpeg.Length - half)) == null, "Out-of-order JPEG displayed prematurely");
                Check(preview.ReadPreviewDatagram(Chunk(1, 1, half, jpeg.Length - half)) == null, "An obsolete frame was displayed");
                byte[] assembled = preview.ReadPreviewDatagram(Chunk(2, 0, 0, half));
                Check(assembled != null && assembled.Length == jpeg.Length && preview.AcceptJpeg(assembled, 0)
                    && assembled.SequenceEqual(jpeg), "Fragmented JPEG did not reassemble");
                preview.StopPreview();
                const string packet = "{\"version\":1,\"people\":[],\"session\":\"current\"}";
                Check(!controller.AcceptPacket(packet, 1, "previous"), "Accepted a previous session's packet");
                Check(controller.AcceptPacket(packet, 1, "current"), "Rejected the current session's packet");

                preview.SetState(DigiPhantCameraState.RequestingPermission, "Test");
                preview.AdvanceConnection(1, controller.LastCameraPacket);
                Check(preview.State == DigiPhantCameraState.RequestingPermission, "Permission wait advanced without a result");
                preview.SetState(DigiPhantCameraState.PermissionDenied, "Test");
                preview.AdvanceConnection(1, controller.LastCameraPacket);
                Check(preview.State == DigiPhantCameraState.PermissionDenied, "Denied state attempted to connect");

                preview.SetState(DigiPhantCameraState.Connecting, "Test");
                Check(!preview.AcceptJpeg(new byte[] { 1, 2, 3, 4 }, 1), "Malformed preview accepted");
                preview.AdvanceConnection(1, controller.LastCameraPacket);
                Check(preview.State == DigiPhantCameraState.ConnectionFailed, "Connection without video did not time out");

                preview.SetState(DigiPhantCameraState.Connecting, "Test");
                Check(preview.AcceptJpeg(jpeg, 2), "Valid preview rejected");
                preview.AdvanceConnection(2, float.NegativeInfinity);
                Check(preview.State == DigiPhantCameraState.ConnectionFailed, "Preview alone marked the camera connected");

                preview.SetState(DigiPhantCameraState.Connecting, "Test");
                Check(controller.AcceptPacket(packet, 3, "current") && preview.AcceptJpeg(jpeg, 3), "Valid feed rejected");
                preview.AdvanceConnection(3, controller.LastCameraPacket);
                Check(preview.State == DigiPhantCameraState.Connected, "Valid preview and pose did not connect");
                preview.AdvanceConnection(7, controller.LastCameraPacket);
                Check(preview.State == DigiPhantCameraState.ConnectionFailed, "An interrupted feed stayed connected");

                preview.SetState(DigiPhantCameraState.Connecting, "Test");
                Check(controller.AcceptPacket(packet, 8, "current") && preview.AcceptJpeg(jpeg, 8), "Reconnect feed rejected");
                preview.AdvanceConnection(8, controller.LastCameraPacket);
                Check(preview.State == DigiPhantCameraState.Connected, "Reconnect did not recover");
                controller.SetInputMode(InputMode.TestSliders);
                Check(preview.State == DigiPhantCameraState.Disconnected, "Switching to manual retained camera resources");

                Debug.Log("DIGIPHANT_CAMERA_VALIDATION_OK | manual, permission wait/denied states, session isolation, first frames, timeout, reconnect");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(image);
                UnityEngine.Object.DestroyImmediate(test);
            }
        }
    }
}

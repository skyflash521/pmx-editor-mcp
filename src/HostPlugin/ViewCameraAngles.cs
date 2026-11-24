using System;
using System.Collections.Generic;
using PEPlugin.SDX;
using PEPlugin.View;

namespace PmxEditorMcp
{
    /// <summary>
    /// PmxView の視点を、中心・X/Y/Z の回転(度)・距離で読み書きするツール。回転の掛け順は、エディタが
    /// VMD のカメラのキーから視点を作るときと同じにする。
    /// </summary>
    public static class ViewCameraAngles
    {
        public const string GetToolName = "view_get_camera_angles";

        public const string SetToolName = "view_set_camera_angles";

        public const string CenterName = "center";

        public const string RotationName = "rotation";

        public const string DistanceName = "distance";

        private const double ToDegree = 180.0 / Math.PI;

        public static void AddTo(McpMethodTable methods, ComposedScreen screen)
        {
            if (methods == null)
            {
                throw new ArgumentNullException(nameof(methods));
            }

            if (screen == null)
            {
                throw new ArgumentNullException(nameof(screen));
            }

            methods.Add(
                GetToolName,
                screen.Method(new List<string>(), ScreenNeeds.View, ScreenRefreshKind.None, Get));
            methods.Add(
                SetToolName,
                screen.Method(
                    new List<string> { CenterName, RotationName, DistanceName },
                    ScreenNeeds.View,
                    ScreenRefreshKind.None,
                    Set));
        }

        private static ComposedEditResult Get(McpMethodContext context, ScreenParts parts)
        {
            Angles now = Angles.Read((IPXPmxViewConnector)parts.View);

            return now.Degrees != null ? ComposedEditResult.Complete(now.Value()) : Flat();
        }

        private static ComposedEditResult Set(McpMethodContext context, ScreenParts parts)
        {
            V3 center = null;
            V3 rotation = null;
            float distance = 0f;
            bool hasDistance;
            string code;
            string message;
            if (!TryOptionalSpot(context, CenterName, ref center, out code, out message)
                || !TryOptionalSpot(context, RotationName, ref rotation, out code, out message)
                || !TryDistance(context, out distance, out hasDistance, out message))
            {
                return ComposedEditResult.Refuse(code ?? ToolEnvelope.InvalidArgument, message);
            }

            IPXPmxViewConnector view = (IPXPmxViewConnector)parts.View;
            Angles wanted = new Angles();
            if (center == null || rotation == null || !hasDistance)
            {
                wanted = Angles.Read(view);
                if ((rotation == null && wanted.Degrees == null) || (!hasDistance && !(wanted.Distance > 0)))
                {
                    return Flat();
                }
            }

            if (center != null)
            {
                wanted.Center = new double[] { center.X, center.Y, center.Z };
            }

            if (rotation != null)
            {
                wanted.Degrees = new double[] { rotation.X, rotation.Y, rotation.Z };
            }

            if (hasDistance)
            {
                wanted.Distance = distance;
            }

            V3 position;
            V3 up;
            V3 target = new V3((float)wanted.Center[0], (float)wanted.Center[1], (float)wanted.Center[2]);
            if (rotation == null)
            {
                Kept(view, target, wanted.Distance, out position, out up);
            }
            else
            {
                wanted.Placed(out position, out up);
            }

            if (Unplaceable(position, target, up))
            {
                return ComposedEditResult.Refuse(
                    ToolEnvelope.InvalidArgument,
                    DistanceName + " が中心の座標に比べて短すぎて、単精度の座標では視点が注視点と重なる。");
            }

            if (rotation == null
                && Lost(view.CameraPosition, view.CameraTarget, position, target)
                && !SameInSingles(Angles.Read(view).Degrees, Angles.Of(target, position, up).Degrees))
            {
                return ComposedEditResult.Refuse(
                    ToolEnvelope.InvalidArgument,
                    DistanceName + " が中心の座標に比べて短すぎて、単精度の座標では省いた回転を保てない。");
            }

            view.SetCameraView(target, position, up);
            view.UpdateView();

            Angles shown = Angles.Read(view);
            return shown.Degrees != null ? ComposedEditResult.Complete(shown.Value()) : Flat();
        }

        /// <summary>
        /// エディタが視点を作れない組か、つまり視点が注視点と重なるか、上の向きが視線と平行かを返す。
        /// </summary>
        private static bool Unplaceable(
            PEPlugin.Pmd.IPEVector3 position, PEPlugin.Pmd.IPEVector3 target, PEPlugin.Pmd.IPEVector3 up)
        {
            double dx = target.X - (double)position.X;
            double dy = target.Y - (double)position.Y;
            double dz = target.Z - (double)position.Z;
            double cx = (dy * up.Z) - (dz * up.Y);
            double cy = (dz * up.X) - (dx * up.Z);
            double cz = (dx * up.Y) - (dy * up.X);

            return (dx == 0 && dy == 0 && dz == 0) || (cx == 0 && cy == 0 && cz == 0);
        }

        /// <summary>
        /// いまの視線の向きと、上の向きをその視線に垂直な面へ移した向きで、<paramref name="target"/> から <paramref name="distance"/> 離れた視点を置く。
        /// </summary>
        private static void Kept(IPXPmxViewConnector view, V3 target, double distance, out V3 position, out V3 up)
        {
            PEPlugin.Pmd.IPEVector3 heldPosition = view.CameraPosition;
            PEPlugin.Pmd.IPEVector3 heldTarget = view.CameraTarget;
            PEPlugin.Pmd.IPEVector3 heldUp = view.CameraUpVector;
            double dx = heldTarget.X - (double)heldPosition.X;
            double dy = heldTarget.Y - (double)heldPosition.Y;
            double dz = heldTarget.Z - (double)heldPosition.Z;
            double scale = distance / Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
            position = new V3(
                (float)(target.X - (dx * scale)),
                (float)(target.Y - (dy * scale)),
                (float)(target.Z - (dz * scale)));
            double length = Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
            double ux = dx / length;
            double uy = dy / length;
            double uz = dz / length;
            double along = (heldUp.X * ux) + (heldUp.Y * uy) + (heldUp.Z * uz);
            up = new V3(
                (float)(heldUp.X - (along * ux)),
                (float)(heldUp.Y - (along * uy)),
                (float)(heldUp.Z - (along * uz)));
        }

        /// <summary>2つの回転の各軸が、単精度へ丸めて -180 を 180 にそろえると同じ値になるかを返す。</summary>
        private static bool SameInSingles(double[] held, double[] placed)
        {
            if (held == null || placed == null)
            {
                return false;
            }

            for (int at = 0; at < held.Length; at++)
            {
                if (Single(held[at]) != Single(placed[at]))
                {
                    return false;
                }
            }

            return true;
        }

        private static float Single(double degrees)
        {
            float rounded = (float)degrees;

            return rounded == -180f ? 180f : rounded;
        }

        /// <summary>
        /// いまの視点から注視点への差で0でなかった成分のどれかが、書き込む視点では0になるかを返す。
        /// </summary>
        private static bool Lost(
            PEPlugin.Pmd.IPEVector3 heldPosition, PEPlugin.Pmd.IPEVector3 heldTarget, V3 position, V3 target)
        {
            return (heldTarget.X != heldPosition.X && target.X == position.X)
                || (heldTarget.Y != heldPosition.Y && target.Y == position.Y)
                || (heldTarget.Z != heldPosition.Z && target.Z == position.Z);
        }

        private static ComposedEditResult Flat()
        {
            return ComposedEditResult.Refuse(
                ToolEnvelope.NotApplicable, "視点が注視点と重なっているか、上の向きが視線と平行で、回転と距離を決められない。");
        }

        private static bool TryOptionalSpot(
            McpMethodContext context, string name, ref V3 spot, out string code, out string message)
        {
            code = null;
            message = null;
            object given;
            if (!context.Params.TryGetValue(name, out given) || given == null)
            {
                return true;
            }

            return ComposedInput.TrySpot(context, name, out spot, out code, out message);
        }

        private static bool TryDistance(
            McpMethodContext context, out float distance, out bool given, out string message)
        {
            distance = 0f;
            message = null;
            object held;
            given = context.Params.TryGetValue(DistanceName, out held) && held != null;
            if (!given)
            {
                return true;
            }

            if (ValueInput.TrySingle(held, out distance) && distance > 0f)
            {
                return true;
            }

            message = DistanceName + " は0より大きい有限の数でなければならない。";

            return false;
        }

        private sealed class Angles
        {
            public double[] Center { get; set; }

            public double[] Degrees { get; set; }

            public double Distance { get; set; }

            /// <summary>
            /// 視点が注視点と重なっているか、上の向きが視線と平行なら、<see cref="Degrees"/> を null にする。
            /// </summary>
            public static Angles Read(IPXPmxViewConnector view)
            {
                return Of(view.CameraTarget, view.CameraPosition, view.CameraUpVector);
            }

            /// <summary>
            /// 視点が注視点と重なっているか、上の向きが視線と平行なら、<see cref="Degrees"/> を null にする。
            /// </summary>
            public static Angles Of(
                PEPlugin.Pmd.IPEVector3 target, PEPlugin.Pmd.IPEVector3 position, PEPlugin.Pmd.IPEVector3 up)
            {
                double dx = target.X - (double)position.X;
                double dy = target.Y - (double)position.Y;
                double dz = target.Z - (double)position.Z;
                double distance = Math.Sqrt((dx * dx) + (dy * dy) + (dz * dz));
                if (Unplaceable(position, target, up))
                {
                    return new Angles
                    {
                        Center = new double[] { target.X, target.Y, target.Z },
                        Distance = distance,
                    };
                }

                dx /= distance;
                dy /= distance;
                dz /= distance;
                double rx = Math.Asin(Math.Max(-1.0, Math.Min(1.0, dy)));
                double ry = Math.Atan2(-dx, dz);
                double yaw = -ry;
                double pitch = -rx;
                double upAlong = (up.X * Math.Sin(yaw) * Math.Sin(pitch))
                    + (up.Y * Math.Cos(pitch))
                    + (up.Z * Math.Cos(yaw) * Math.Sin(pitch));
                double upAcross = (up.X * Math.Cos(yaw)) - (up.Z * Math.Sin(yaw));
                double rz = -Math.Atan2(-upAcross, upAlong);
                return new Angles
                {
                    Center = new double[] { target.X, target.Y, target.Z },
                    Degrees = new[] { Wrapped(rx * ToDegree), Wrapped(ry * ToDegree), Wrapped(rz * ToDegree) },
                    Distance = distance,
                };
            }

            public void Placed(out V3 position, out V3 up)
            {
                double sy;
                double cy;
                double sp;
                double cp;
                double sr;
                double cr;
                Turned(-Degrees[1], out sy, out cy);
                Turned(-Degrees[0], out sp, out cp);
                Turned(-Degrees[2], out sr, out cr);
                double fx = cp * sy;
                double fy = -sp;
                double fz = cp * cy;
                position = new V3(
                    (float)(Center[0] - (Distance * fx)),
                    (float)(Center[1] - (Distance * fy)),
                    (float)(Center[2] - (Distance * fz)));
                up = new V3(
                    (float)((-sr * cy) + (cr * sp * sy)),
                    (float)(cr * cp),
                    (float)((sr * sy) + (cr * sp * cy)));
            }

            /// <summary>
            /// <paramref name="degrees"/> 度の正弦と余弦を返す。直角の倍数では、0・1・-1 をそのまま返す。
            /// </summary>
            private static void Turned(double degrees, out double sine, out double cosine)
            {
                double folded = degrees % 360.0;
                if (folded < 0)
                {
                    folded += 360.0;
                }

                switch (folded)
                {
                    case 0.0:
                        sine = 0.0;
                        cosine = 1.0;
                        return;
                    case 90.0:
                        sine = 1.0;
                        cosine = 0.0;
                        return;
                    case 180.0:
                        sine = 0.0;
                        cosine = -1.0;
                        return;
                    case 270.0:
                        sine = -1.0;
                        cosine = 0.0;
                        return;
                }

                sine = Math.Sin(folded / ToDegree);
                cosine = Math.Cos(folded / ToDegree);
            }

            public IDictionary<string, object> Value()
            {
                return new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    { CenterName, new object[] { Center[0], Center[1], Center[2] } },
                    { RotationName, new object[] { Degrees[0], Degrees[1], Degrees[2] } },
                    { DistanceName, Distance },
                };
            }

            /// <summary>-180 より大きく 180 以下へ畳む。</summary>
            private static double Wrapped(double degrees)
            {
                double folded = degrees % 360.0;
                if (folded > 180.0)
                {
                    folded -= 360.0;
                }
                else if (folded <= -180.0)
                {
                    folded += 360.0;
                }

                return folded;
            }
        }
    }
}

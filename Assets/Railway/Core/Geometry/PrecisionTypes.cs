using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace ModelRailway
{
    // Authoritative coordinates are DOUBLE MILLIMETRES. Unity vectors are presentation only.
    /// <summary>Represents an X/Z point in the layout plane using double millimetres.</summary>
    [Serializable]
    public struct MmPoint
    {
        /// <summary>X and Z coordinates in the layout plane, in millimetres.</summary>
        public double x,
            z;

        /// <summary>Creates a millimetre Point from the supplied values.</summary>
        /// <param name="x">X coordinate, in millimetres.</param>
        /// <param name="z">Z coordinate, in millimetres.</param>
        public MmPoint(double x, double z)
        {
            this.x = x;
            this.z = z;
        }

        /// <summary>Adds two board-plane positions or offsets component by component.</summary>
        /// <param name="a">First X/Z point or offset, in millimetres.</param>
        /// <param name="b">Second X/Z point or offset, in millimetres.</param>
        /// <returns>The component-wise sum in board X/Z millimetres.</returns>
        public static MmPoint operator +(MmPoint a, MmPoint b) => new MmPoint(a.x + b.x, a.z + b.z);

        /// <summary>Subtracts the second board-plane point or offset component by component.</summary>
        /// <param name="a">X/Z point or offset to subtract from, in millimetres.</param>
        /// <param name="b">X/Z point or offset to subtract, in millimetres.</param>
        /// <returns>The component-wise difference in board X/Z millimetres.</returns>
        public static MmPoint operator -(MmPoint a, MmPoint b) => new MmPoint(a.x - b.x, a.z - b.z);

        /// <summary>Scales both board-plane coordinates by one factor.</summary>
        /// <param name="a">Point or offset to scale, in millimetres.</param>
        /// <param name="b">Dimensionless scale factor.</param>
        /// <returns>The scaled X/Z point or offset, in millimetres.</returns>
        public static MmPoint operator *(MmPoint a, double b) => new MmPoint(a.x * b, a.z * b);

        /// <summary>Gets the distance of this point from the layout origin.</summary>
        /// <value>Euclidean distance from the origin in the X/Z plane, in millimetres.</value>
        public double Length => Math.Sqrt(x * x + z * z);

        /// <summary>Rotates this layout-plane point around the origin by the supplied yaw, in radians.</summary>
        /// <param name="a">Rotation angle around the origin, in radians.</param>
        /// <returns>The rotated layout-plane point in millimetres.</returns>
        public MmPoint Rotate(double a) =>
            new MmPoint(x * Math.Cos(a) + z * Math.Sin(a), -x * Math.Sin(a) + z * Math.Cos(a));

        /// <summary>Calculates the dot product of two layout-plane vectors.</summary>
        /// <param name="a">First vector operand.</param>
        /// <param name="b">Second vector operand.</param>
        /// <returns>The scalar dot product of the two point vectors.</returns>
        public static double Dot(MmPoint a, MmPoint b) => a.x * b.x + a.z * b.z;

        /// <summary>Converts this millimetre point to a Unity Vector3 in metres at the supplied height.</summary>
        /// <param name="yMetres">Numeric y Metres supplied to this operation.</param>
        /// <returns>A Unity Vector3 in metres for presentation.</returns>
        public Vector3 Render(double yMetres) => new Vector3((float)(x / 1000.0), (float)yMetres, (float)(z / 1000.0));

        /// <summary>Formats this value as display text.</summary>
        /// <returns>The resulting display or serialized text.</returns>
        public override string ToString() =>
            x.ToString("R", CultureInfo.InvariantCulture)
            + ", "
            + z.ToString("R", CultureInfo.InvariantCulture)
            + " mm";
    }

    // Authoritative path positions use millimetres in a right-handed layout frame: x across,
    // y elevation, z along the board. Existing planar geometry is lifted into y=0.
    /// <summary>Represents a 3D layout position using double millimetres.</summary>
    [Serializable]
    public readonly struct TrackPoint3
    {
        /// <summary>World X, Y, and Z position coordinates, in millimetres.</summary>
        public readonly double xMm,
            yMm,
            zMm;

        /// <summary>Creates a Track Point3 from the supplied values.</summary>
        /// <param name="xMm">X coordinate in millimetres.</param>
        /// <param name="yMm">Y coordinate in millimetres.</param>
        /// <param name="zMm">Z coordinate in millimetres.</param>
        public TrackPoint3(double xMm, double yMm, double zMm)
        {
            this.xMm = xMm;
            this.yMm = yMm;
            this.zMm = zMm;
        }

        /// <summary>Gets this position's projection onto the board plane.</summary>
        /// <value>The X/Z coordinates in millimetres, with elevation omitted.</value>
        public MmPoint Ground => new MmPoint(xMm, zMm);

        /// <summary>Gets the distance of this position from the world origin.</summary>
        /// <value>Euclidean distance in world X/Y/Z millimetres.</value>
        public double Distance => Math.Sqrt(xMm * xMm + yMm * yMm + zMm * zMm);

        /// <summary>Rotates this world position around the vertical axis while preserving its elevation.</summary>
        /// <param name="radians">Angle radians in radians.</param>
        /// <returns>The rotated world position in millimetres, with elevation unchanged.</returns>
        public TrackPoint3 RotateYaw(double radians)
        {
            var ground = Ground.Rotate(radians);
            return new TrackPoint3(ground.x, yMm, ground.z);
        }

        /// <summary>Converts this millimetre position to a Unity Vector3 in metres.</summary>
        /// <param name="verticalOffsetMetres">Numeric vertical Offset Metres supplied to this operation.</param>
        /// <returns>A Unity Vector3 in metres for presentation.</returns>
        public Vector3 Render(double verticalOffsetMetres = 0) =>
            new Vector3((float)(xMm / 1000), (float)(yMm / 1000 + verticalOffsetMetres), (float)(zMm / 1000));

        /// <summary>Translates a 3D position by a direction or displacement vector.</summary>
        /// <param name="a">World position, in millimetres.</param>
        /// <param name="b">World-space displacement, in millimetres.</param>
        /// <returns>The translated world position, in millimetres.</returns>
        public static TrackPoint3 operator +(TrackPoint3 a, TrackVector3 b) =>
            new TrackPoint3(a.xMm + b.x, a.yMm + b.y, a.zMm + b.z);

        /// <summary>Moves a 3D position backward by a direction or displacement vector.</summary>
        /// <param name="a">World position, in millimetres.</param>
        /// <param name="b">World-space displacement to subtract, in millimetres.</param>
        /// <returns>The translated world position, in millimetres.</returns>
        public static TrackPoint3 operator -(TrackPoint3 a, TrackVector3 b) =>
            new TrackPoint3(a.xMm - b.x, a.yMm - b.y, a.zMm - b.z);

        /// <summary>Calculates the world-space displacement from one position to another.</summary>
        /// <param name="a">Position at the end of the displacement, in millimetres.</param>
        /// <param name="b">Position at the start of the displacement, in millimetres.</param>
        /// <returns>The vector from <paramref name="b"/> to <paramref name="a"/>.</returns>
        public static TrackVector3 operator -(TrackPoint3 a, TrackPoint3 b) =>
            new TrackVector3(a.xMm - b.xMm, a.yMm - b.yMm, a.zMm - b.zMm);

        /// <summary>Formats this value as display text.</summary>
        /// <returns>The resulting display or serialized text.</returns>
        public override string ToString() =>
            xMm.ToString("R", CultureInfo.InvariantCulture)
            + ", "
            + yMm.ToString("R", CultureInfo.InvariantCulture)
            + ", "
            + zMm.ToString("R", CultureInfo.InvariantCulture)
            + " mm";
    }

    /// <summary>Represents a 3D vector using double-precision world-axis components.</summary>
    [Serializable]
    public readonly struct TrackVector3
    {
        /// <summary>Double-precision X, Y, and Z components; units depend on the represented vector.</summary>
        public readonly double x,
            y,
            z;

        /// <summary>Creates a Track Vector3 from the supplied values.</summary>
        /// <param name="x">X component.</param>
        /// <param name="y">Y component.</param>
        /// <param name="z">Z component.</param>
        public TrackVector3(double x, double y, double z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }

        /// <summary>Gets the magnitude of this vector.</summary>
        /// <value>Euclidean magnitude in the same units as the components.</value>
        public double Length => Math.Sqrt(x * x + y * y + z * z);

        /// <summary>Gets this vector scaled to unit length.</summary>
        /// <value>A unit vector, or the zero vector when this vector has zero length.</value>
        public TrackVector3 Normalized
        {
            get
            {
                double n = Length;
                return n > 0 ? this * (1 / n) : default;
            }
        }

        /// <summary>Rotates this direction around the vertical axis while preserving its vertical component.</summary>
        /// <param name="radians">Rotation about the vertical axis, in radians.</param>
        /// <returns>The rotated double-precision vector.</returns>
        public TrackVector3 RotateYaw(double radians)
        {
            var ground = new MmPoint(x, z).Rotate(radians);
            return new TrackVector3(ground.x, y, ground.z);
        }

        /// <summary>Normalizes this direction and converts it to a Unity Vector3.</summary>
        /// <returns>A normalized Unity Vector3 for presentation.</returns>
        public Vector3 Render()
        {
            var n = Normalized;
            return new Vector3((float)n.x, (float)n.y, (float)n.z);
        }

        /// <summary>Adds two world-space vectors component by component.</summary>
        /// <param name="a">First vector.</param>
        /// <param name="b">Second vector with matching units.</param>
        /// <returns>The component-wise sum in the input units.</returns>
        public static TrackVector3 operator +(TrackVector3 a, TrackVector3 b) =>
            new TrackVector3(a.x + b.x, a.y + b.y, a.z + b.z);

        /// <summary>Subtracts the second world-space vector component by component.</summary>
        /// <param name="a">Vector to subtract from.</param>
        /// <param name="b">Vector to subtract, with matching units.</param>
        /// <returns>The component-wise difference in the input units.</returns>
        public static TrackVector3 operator -(TrackVector3 a, TrackVector3 b) =>
            new TrackVector3(a.x - b.x, a.y - b.y, a.z - b.z);

        /// <summary>Scales each component of a world-space vector by one factor.</summary>
        /// <param name="a">Vector to scale.</param>
        /// <param name="scale">Dimensionless scale factor.</param>
        /// <returns>The scaled vector in the same units as the input.</returns>
        public static TrackVector3 operator *(TrackVector3 a, double scale) =>
            new TrackVector3(a.x * scale, a.y * scale, a.z * scale);

        /// <summary>Divides each component of a world-space vector by one factor.</summary>
        /// <param name="a">Vector to divide.</param>
        /// <param name="scale">Nonzero divisor.</param>
        /// <returns>The scaled vector in the same units as the input.</returns>
        public static TrackVector3 operator /(TrackVector3 a, double scale) =>
            new TrackVector3(a.x / scale, a.y / scale, a.z / scale);

        /// <summary>Calculates the dot product of two 3D vectors.</summary>
        /// <param name="a">First vector operand.</param>
        /// <param name="b">Second vector operand.</param>
        /// <returns>The Dot double returned by this operation.</returns>
        public static double Dot(TrackVector3 a, TrackVector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
    }
}

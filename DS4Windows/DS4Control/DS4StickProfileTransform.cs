/*
DS4Windows
Copyright (C) 2023 Travis Nickles
Copyright (C) 2026 hbashton

Shared profile equations moved from Mapping.cs. GNU GPL version 3 or later;
see the project license.
*/
using System;

namespace DS4Windows;

internal static class DS4StickProfileTransform
{
    // Measure travel after rotation and calibration. A curve, square stick or
    // anti-deadzone must not change how far the player has to push to turn.
    internal static double VerticalAssistScale(int percent,
        in DS4MappedStickAxis x, in DS4MappedStickAxis y)
    {
        if (percent == 0) return 1;
        double dy = y.ProfileCoordinate - 128;
        double vertical = Math.Abs(dy) / (dy < 0 ? 128 : 127);
        if (vertical <= 0.5) return 1;

        double dx = x.ProfileCoordinate - 128;
        double horizontal = Math.Abs(dx) / (dx < 0 ? 128 : 127);
        double threshold = (2 * vertical - 1) * (percent / 100.0);
        if (horizontal <= threshold) return 0;
        if (horizontal >= 2 * threshold) return 1;

        // Ease back to the original X response. The 50% cap ensures that
        // genuine diagonals are always outside the transition.
        double t = (horizontal - threshold) / threshold;
        return t * t * (3 - 2 * t);
    }

    internal static void ApplyVerticalAssist(ref DS4MappedStickAxis x, double scale)
    {
        if (scale == 1) return;
        Store(ref x, 128 + (x.ProfileCoordinate - 128) * scale, x.IsHighResolution, round: true);
    }

    internal static void ApplyDeadzoneAndOuter(StickDeadZoneInfo mod,
        ref DS4MappedStickAxis x, ref DS4MappedStickAxis y, ref byte outer)
    {
        bool coupledPrecision = x.IsHighResolution || y.IsHighResolution;
        bool radial = mod.deadzoneType == StickDeadZoneInfo.DeadZoneType.Radial;
        bool preciseX = radial ? coupledPrecision : x.IsHighResolution;
        bool preciseY = radial ? coupledPrecision : y.IsHighResolution;
        if (mod.deadzoneType == StickDeadZoneInfo.DeadZoneType.Radial)
        {
            int lsDeadzone = mod.deadZone;
            double antiDeadzone = AntiDeadzoneFraction(mod.antiDeadZone);
            bool hasAntiDeadzone = antiDeadzone > 0;
            int lsMaxZone = mod.maxZone;
            double lsMaxOutput = mod.maxOutput;
            double lsVerticalScale = mod.verticalScale;
            bool interpret = hasAntiDeadzone || lsMaxZone != 100 || lsMaxOutput != 100.0 || mod.maxOutputForce || lsVerticalScale != StickDeadZoneInfo.DEFAULT_VERTICAL_SCALE;

            if (lsDeadzone > 0 || interpret)
            {
                double dx = x.ProfileCoordinate - 128;
                double dy = y.ProfileCoordinate - 128;
                if (hasAntiDeadzone)
                {
                    dx = EqualizeNegativeTravel(dx);
                    dy = EqualizeNegativeTravel(dy);
                }
                double lsSquared = Math.Pow(dx, 2) + Math.Pow(dy, 2);
                double lsDeadzoneSquared = Math.Pow(lsDeadzone, 2);
                if (lsDeadzone > 0 && lsSquared <= lsDeadzoneSquared)
                {
                    Store(ref x, 128, preciseX);
                    Store(ref y, 128, preciseY);
                }
                else if ((lsDeadzone > 0 && lsSquared > lsDeadzoneSquared) || interpret)
                {
                    double r = Math.Atan2(-dy, dx);
                    double maxXValue = x.ProfileCoordinate >= 128.0 ? 127.0 : -128;
                    double maxYValue = y.ProfileCoordinate >= 128.0 ? 127.0 : -128;
                    double ratio = lsMaxZone / 100.0;
                    double maxOutRatio = lsMaxOutput / 100.0;
                    double verticalScale = lsVerticalScale / 100.0;

                    double maxZoneXNegValue = (ratio * -128) + 128;
                    double maxZoneXPosValue = (ratio * 127) + 128;
                    double maxZoneYNegValue = maxZoneXNegValue;
                    double maxZoneYPosValue = maxZoneXPosValue;
                    double maxZoneX = x.ProfileCoordinate >= 128.0 ? (maxZoneXPosValue - 128.0) : (maxZoneXNegValue - 128.0);
                    double maxZoneY = y.ProfileCoordinate >= 128.0 ? (maxZoneYPosValue - 128.0) : (maxZoneYNegValue - 128.0);

                    double tempLsXDead = 0.0, tempLsYDead = 0.0;
                    double tempOutputX = 0.0, tempOutputY = 0.0;
                    if (lsDeadzone > 0)
                    {
                        tempLsXDead = Math.Abs(Math.Cos(r)) * (lsDeadzone / 127.0) * maxXValue;
                        tempLsYDead = Math.Abs(Math.Sin(r)) * (lsDeadzone / 127.0) * maxYValue;

                        if (lsSquared > lsDeadzoneSquared)
                        {
                            double currentX = Global.Clamp(maxZoneXNegValue, x.ProfileCoordinate, maxZoneXPosValue);
                            double currentY = Global.Clamp(maxZoneYNegValue, y.ProfileCoordinate, maxZoneYPosValue);
                            tempOutputX = ((currentX - 128.0 - tempLsXDead) / (maxZoneX - tempLsXDead));
                            tempOutputY = ((currentY - 128.0 - tempLsYDead) / (maxZoneY - tempLsYDead));
                        }
                    }
                    else
                    {
                        double currentX = Global.Clamp(maxZoneXNegValue, x.ProfileCoordinate, maxZoneXPosValue);
                        double currentY = Global.Clamp(maxZoneYNegValue, y.ProfileCoordinate, maxZoneYPosValue);
                        tempOutputX = (currentX - 128.0) / maxZoneX;
                        tempOutputY = (currentY - 128.0) / maxZoneY;
                    }

                    if (lsVerticalScale != StickDeadZoneInfo.DEFAULT_VERTICAL_SCALE)
                    {
                        tempOutputY = Math.Min(Math.Max(tempOutputY * verticalScale, 0.0), 1.0);
                    }

                    if (lsMaxOutput != 100.0 || mod.maxOutputForce)
                    {
                        double maxOutXRatio = Math.Abs(Math.Cos(r)) * maxOutRatio;
                        // Expand output a bit
                        maxOutXRatio = Math.Min(maxOutXRatio / 0.99, 1.0);

                        double maxOutYRatio = Math.Abs(Math.Sin(r)) * maxOutRatio;
                        // Expand output a bit
                        maxOutYRatio = Math.Min(maxOutYRatio / 0.99, 1.0);

                        tempOutputX = Math.Min(Math.Max(tempOutputX, 0.0), maxOutXRatio);
                        tempOutputY = Math.Min(Math.Max(tempOutputY, 0.0), maxOutYRatio);
                    }

                    double tempLsXAntiDeadPercent = hasAntiDeadzone ? antiDeadzone * Math.Abs(Math.Cos(r)) : 0;
                    double tempLsYAntiDeadPercent = hasAntiDeadzone ? antiDeadzone * Math.Abs(Math.Sin(r)) : 0;

                    if (tempOutputX > 0.0)
                    {
                        Store(ref x, ((1.0 - tempLsXAntiDeadPercent) * tempOutputX + tempLsXAntiDeadPercent) * maxXValue + 128.0,
                            preciseX, round: hasAntiDeadzone);
                    }
                    else
                    {
                        Store(ref x, 128, preciseX);
                    }

                    if (tempOutputY > 0.0)
                    {
                        Store(ref y, ((1.0 - tempLsYAntiDeadPercent) * tempOutputY + tempLsYAntiDeadPercent) * maxYValue + 128.0,
                            preciseY, round: hasAntiDeadzone);
                    }
                    else
                    {
                        Store(ref y, 128, preciseY);
                    }
                }
            }

            // Outer binding consumes the post-deadzone vector, before later
            // sensitivity/square/curve stages. Only its final output is a byte.
            outer = 0;
            if (x.ProfileCoordinate != 128 || y.ProfileCoordinate != 128)
            {
                double adjustX = x.ProfileCoordinate - 128;
                double adjustY = y.ProfileCoordinate - 128;
                double r = Math.Atan2(-adjustY, adjustX);
                double hyp = Math.Sqrt((adjustX * adjustX) + (adjustY * adjustY));

                if (hyp != 0.0)
                {
                    double tempX = (Math.Abs(Math.Cos(r)) * (x.ProfileCoordinate >= 128 ? 127 : 128));
                    if (!coupledPrecision) tempX = (int)tempX;
                    double tempY = (Math.Abs(Math.Sin(r)) * (y.ProfileCoordinate >= 128 ? 127 : 128));
                    if (!coupledPrecision) tempY = (int)tempY;
                    double maxValue = Math.Sqrt((tempX * tempX) + (tempY * tempY));
                    double ratio = hyp / maxValue;
                    if (ratio > 1.0) ratio = 1.0;
                    double currentValue = ratio * 255.0;
                    double deadValue = mod.outerBindDeadZone * 0.01 * 255.0;
                    if (!mod.outerBindInvert && currentValue > deadValue)
                    {
                        double outputRatio = (currentValue - deadValue) / (double)(255.0 - deadValue);
                        outer = (byte)(outputRatio * 255);
                    }
                    else if (mod.outerBindInvert && currentValue < deadValue)
                    {
                        double outputRatio = (deadValue - currentValue) / (double)deadValue;
                        outer = (byte)(outputRatio * 255);
                    }
                }
            }
        }
        else if (mod.deadzoneType == StickDeadZoneInfo.DeadZoneType.Axial)
        {
            ref StickDeadZoneInfo.AxisDeadZoneInfo xAxisDeadInfo = ref mod.xAxisDeadInfo;
            if (xAxisDeadInfo.deadZone > 0 || xAxisDeadInfo.antiDeadZone > 0 || xAxisDeadInfo.maxZone != 100 || xAxisDeadInfo.maxOutput != 100)
            {
                double distVal = Math.Abs(x.ProfileCoordinate - 128);
                if (xAxisDeadInfo.deadZone > 0 && distVal <= xAxisDeadInfo.deadZone)
                {
                    Store(ref x, 128, preciseX);
                }
                else if ((xAxisDeadInfo.deadZone > 0 && distVal > xAxisDeadInfo.deadZone) || xAxisDeadInfo.antiDeadZone > 0 || xAxisDeadInfo.maxZone != 100 || xAxisDeadInfo.maxOutput != 100)
                {
                    double maxAxisValue = x.ProfileCoordinate >= 128.0 ? 127.0 : -128.0;
                    double ratio = xAxisDeadInfo.maxZone / 100.0;
                    double maxOutRatio = xAxisDeadInfo.maxOutput / 100.0;

                    double maxZoneNegValue = (ratio * -128.0) + 128.0;
                    double maxZonePosValue = (ratio * 127.0) + 128.0;
                    double maxZone = x.ProfileCoordinate >= 128.0 ? (maxZonePosValue - 128.0) : (maxZoneNegValue - 128.0);

                    double tempDead = (xAxisDeadInfo.deadZone > 0) ? ((xAxisDeadInfo.deadZone / 127.0) * maxAxisValue) : 0.0;
                    double currentVal = Global.Clamp(maxZoneNegValue, x.ProfileCoordinate, maxZonePosValue);
                    double tempOutput = (currentVal - 128.0 - tempDead) / (maxZone - tempDead);

                    if (xAxisDeadInfo.maxOutput != 100.0)
                    {
                        // Expand output a bit
                        maxOutRatio = Math.Min(maxOutRatio / 0.99, 1.0);
                        tempOutput = Math.Min(Math.Max(tempOutput, 0.0), maxOutRatio);
                    }

                    double tempAntiDeadPercent = AntiDeadzoneFraction(xAxisDeadInfo.antiDeadZone);

                    if (tempOutput > 0.0)
                    {
                        Store(ref x, ((1.0 - tempAntiDeadPercent) * tempOutput + tempAntiDeadPercent) * maxAxisValue + 128.0,
                            preciseX, round: tempAntiDeadPercent > 0);
                    }
                    else
                    {
                        Store(ref x, 128, preciseX);
                    }
                }
            }

            ref StickDeadZoneInfo.AxisDeadZoneInfo yAxisDeadInfo = ref mod.yAxisDeadInfo;
            if (yAxisDeadInfo.deadZone > 0 || yAxisDeadInfo.antiDeadZone > 0 || yAxisDeadInfo.maxZone != 100 || yAxisDeadInfo.maxOutput != 100)
            {
                double distVal = Math.Abs(y.ProfileCoordinate - 128);
                if (yAxisDeadInfo.deadZone > 0 && distVal <= yAxisDeadInfo.deadZone)
                {
                    Store(ref y, 128, preciseY);
                }
                else if ((yAxisDeadInfo.deadZone > 0 && distVal > yAxisDeadInfo.deadZone) || yAxisDeadInfo.antiDeadZone > 0 || yAxisDeadInfo.maxZone != 100 || yAxisDeadInfo.maxOutput != 100)
                {
                    double maxAxisValue = y.ProfileCoordinate >= 128.0 ? 127.0 : -128.0;
                    double ratio = yAxisDeadInfo.maxZone / 100.0;
                    double maxOutRatio = yAxisDeadInfo.maxOutput / 100.0;

                    double maxZoneNegValue = (ratio * -128.0) + 128.0;
                    double maxZonePosValue = (ratio * 127.0) + 128.0;
                    double maxZone = y.ProfileCoordinate >= 128.0 ? (maxZonePosValue - 128.0) : (maxZoneNegValue - 128.0);

                    double tempDead = (yAxisDeadInfo.deadZone > 0) ? ((yAxisDeadInfo.deadZone / 127.0) * maxAxisValue) : 0.0;
                    double currentVal = Global.Clamp(maxZoneNegValue, y.ProfileCoordinate, maxZonePosValue);
                    double tempOutput = (currentVal - 128.0 - tempDead) / (maxZone - tempDead);

                    if (yAxisDeadInfo.maxOutput != 100.0)
                    {
                        // Expand output a bit
                        maxOutRatio = Math.Min(maxOutRatio / 0.99, 1.0);
                        tempOutput = Math.Min(Math.Max(tempOutput, 0.0), maxOutRatio);
                    }

                    double tempAntiDeadPercent = AntiDeadzoneFraction(yAxisDeadInfo.antiDeadZone);

                    if (tempOutput > 0.0)
                    {
                        Store(ref y, ((1.0 - tempAntiDeadPercent) * tempOutput + tempAntiDeadPercent) * maxAxisValue + 128.0,
                            preciseY, round: tempAntiDeadPercent > 0);
                    }
                    else
                    {
                        Store(ref y, 128, preciseY);
                    }
                }
            }
        }
    }

    internal static void ApplyOutputCurve(StickDeadZoneInfo mod, int mode, BezierCurve curve,
        ref DS4MappedStickAxis x, ref DS4MappedStickAxis y)
    {
        if (mode is < 1 or > 6 || (x.ProfileCoordinate == 128 && y.ProfileCoordinate == 128))
            return;

        bool radial = mod.deadzoneType == StickDeadZoneInfo.DeadZoneType.Radial;
        bool axial = mod.deadzoneType == StickDeadZoneInfo.DeadZoneType.Axial;
        if (mode == 6 && !radial && !axial)
            return;

        // Take one immutable custom curve snapshot for both stick axes.
        BezierCurve.NormalizedEvaluator evaluator = mode == 6 ? curve.CaptureEvaluator() : null;
        // A diagonal Bezier is identity. Even projecting onto and off a byte LUT
        // can lose a count, so preserve the entire result of earlier profile stages.
        if (evaluator == BezierCurve.NormalizedEvaluator.Linear)
            return;

        bool continuous = mode == 6 && mod.highPrecisionCustomCurve;
        bool coupledPrecision = x.IsHighResolution || y.IsHighResolution;
        bool preciseX = radial ? coupledPrecision : x.IsHighResolution;
        bool preciseY = radial ? coupledPrecision : y.IsHighResolution;
        double antiDeadzoneX = AntiDeadzoneFraction(radial ? mod.antiDeadZone : mod.xAxisDeadInfo.antiDeadZone);
        double antiDeadzoneY = radial ? antiDeadzoneX : AntiDeadzoneFraction(mod.yAxisDeadInfo.antiDeadZone);
        double dx = x.ProfileCoordinate - 128;
        double dy = y.ProfileCoordinate - 128;
        double capX = 0, capY = 0;
        if (radial)
        {
            double angle = antiDeadzoneX > 0
                ? Math.Atan2(-EqualizeNegativeTravel(dy), EqualizeNegativeTravel(dx))
                : Math.Atan2(-dy, dx);
            capX = Math.Max(Math.Abs(dx), Math.Abs(Math.Cos(angle)) * (dx >= 0 ? 127 : 128));
            capY = Math.Max(Math.Abs(dy), Math.Abs(Math.Sin(angle)) * (dy >= 0 ? 127 : 128));
        }
        else if (axial)
        {
            capX = dx >= 0 ? 127 : 128;
            capY = dy >= 0 ? 127 : 128;
        }

        ApplyCurveAxis(ref x, capX > 0 ? dx / capX : 0, capX, antiDeadzoneX, mode, radial, preciseX, curve, evaluator, continuous);
        ApplyCurveAxis(ref y, capY > 0 ? dy / capY : 0, capY, antiDeadzoneY, mode, radial, preciseY, curve, evaluator, continuous);
    }

    private static void ApplyCurveAxis(ref DS4MappedStickAxis axis, double ratio, double cap, double antiDeadzone,
        int mode, bool radial, bool precise, BezierCurve curve, BezierCurve.NormalizedEvaluator evaluator, bool continuous)
    {
        if (mode == 6 && !continuous && !precise && antiDeadzone == 0)
        {
            if (radial)
            {
                // Keep the original byte LUT path for legacy axes without an anti-deadzone.
                double maximum = axis.LegacyValue >= 128 ? 127.0 : 128.0;
                byte vectorByte = (byte)(ratio * maximum + 128.0);
                byte curvedByte = curve.arrayBezierLUT[vectorByte];
                Store(ref axis, (curvedByte - 128.0) / maximum * cap + 128.0, false);
            }
            else
            {
                axis = DS4MappedStickAxis.FromLegacy(curve.arrayBezierLUT[axis.LegacyValue]);
            }
            return;
        }

        if (ratio == 0)
        {
            Store(ref axis, 128, precise);
            return;
        }

        // The deadzone stage already added the anti-deadzone. Evaluate only
        // the travel from that minimum to full output, then restore the minimum.
        double remaining = 1.0 - antiDeadzone;
        double input = Math.Abs(ratio);
        if (antiDeadzone > 0)
            input = remaining == 0 ? 0 : Math.Clamp((input - antiDeadzone) / remaining, 0, 1);
        double curved = input;
        if (mode < 6)
            curved = EvaluateBuiltInCurve(mode, input);
        else if (evaluator.TryEvaluateNormalized(input, out double output))
            curved = output;
        double signed = Math.CopySign(antiDeadzone + remaining * curved, ratio);
        Store(ref axis, 128 + signed * cap, precise, round: antiDeadzone > 0 || continuous);
    }

    private static double EvaluateBuiltInCurve(int mode, double input)
    {
        double inner = input - 1.0;
        return mode switch
        {
            1 => input <= 0.4 ? 0.8 * input : input <= 0.75 ? input - 0.08 : input * 1.32 - 0.32,
            2 => input * input,
            3 => input * input * input,
            4 => -input * (input - 2.0),
            5 => inner * inner * inner + 1.0,
            _ => input,
        };
    }

    private static double AntiDeadzoneFraction(int percent) => Math.Clamp(percent, 0, 100) * 0.01;

    // Express each half of the physical byte range in the same units when
    // calculating the direction and radius of a radial anti-deadzone.
    private static double EqualizeNegativeTravel(double offset) =>
        offset < 0 ? offset * (127.0 / 128.0) : offset;

    private static void Store(ref DS4MappedStickAxis axis, double coordinate, bool precise, bool round = false)
    {
        if (precise)
            // Saturate finite transform roundoff/overshoot at the profile
            // limits; nonfinite calculations still fail neutral in the carrier.
            DS4MappedStickAxis.TryFromProfileCoordinate(
                double.IsFinite(coordinate) ? Math.Clamp(coordinate, 0.0, 255.0) : coordinate,
                out axis);
        else if (round)
            axis = DS4MappedStickAxis.FromLegacy((byte)Math.Clamp(
                128 + Math.Round(coordinate - 128, MidpointRounding.AwayFromZero), 0, 255));
        else
            axis = DS4MappedStickAxis.FromLegacy((byte)coordinate);
    }
}

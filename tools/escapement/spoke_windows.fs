FeatureScript 3132;
import(path : "onshape/std/common.fs", version : "3132.0");

// Spoke windows - cuts the same parallel-sided spoke windows as the Cycloid gear "Lightweight" option,
// but into ANY existing gear part (spur gears from the public Spur Gear feature, the barrel, etc.).
//
// Pick one flat face of the gear. The feature finds:
//   * the axis: the centre you pick (vertex, mate connector or circle), or else the smallest full circle on
//     that face (normally the bore);
//   * the tooth roots: the closest approach of the face's outer edges to the axis.
// Then it keeps a rim under the teeth and a hub you size yourself (make it cover any pinion or tube on
// the same part), and cuts windows between straight spokes, or Y (split) spokes: a wider stem from the hub that
// forks into two arms, so the rim is held at twice as many points.
// Amount: 100 % = the biggest windows that keep the minimum spoke width, rim and hub; lower values shrink every
// window edge inward by the same amount (spokes get wider, rim and hub thicker); 0 % = solid.
// 2.4 mm spokes = 6 lines of a 0.4 mm nozzle.

const SW_PCT_BOUNDS = { (unitless) : [0, 90, 100] } as RealBoundSpec;
const SW_SPOKE_BOUNDS = { (unitless) : [3, 5, 12] } as IntegerBoundSpec;
const SW_WIDTH_BOUNDS = { (millimeter) : [0.8, 2.4, 20] } as LengthBoundSpec;
const SW_RIM_BOUNDS = { (millimeter) : [0.8, 2.5, 30] } as LengthBoundSpec;
const SW_CORNER_BOUNDS = { (millimeter) : [0, 2, 20] } as LengthBoundSpec;
const SW_HUB_BOUNDS = { (millimeter) : [1, 20, 500] } as LengthBoundSpec;
const SW_DEPTH_BOUNDS = { (millimeter) : [0.1, 5, 500] } as LengthBoundSpec;
const SW_SPLIT_BOUNDS = { (unitless) : [10, 45, 90] } as RealBoundSpec;
const SW_SPREAD_BOUNDS = { (unitless) : [10, 50, 95] } as RealBoundSpec;

export enum SpokeStyle
{
    annotation { "Name" : "Straight" }
    STRAIGHT,
    annotation { "Name" : "Y (split)" }
    Y_SPLIT
}

annotation { "Feature Type Name" : "Spoke windows", "Feature Name Template" : "Spoke windows (#spokes)" }
export const spokeWindows = defineFeature(function(context is Context, id is Id, definition is map)
    precondition
    {
        annotation { "Name" : "Gear face (flat)", "Filter" : EntityType.FACE && GeometryType.PLANE, "MaxNumberOfPicks" : 1 }
        definition.face is Query;

        annotation { "Name" : "Centre (optional: vertex, mate connector or circle)",
                     "Filter" : (EntityType.VERTEX || EntityType.EDGE && GeometryType.CIRCLE || BodyType.MATE_CONNECTOR), "MaxNumberOfPicks" : 1 }
        definition.center is Query;

        annotation { "Name" : "Hub diameter (keep solid around the axis)" }
        isLength(definition.hubDiameter, SW_HUB_BOUNDS);

        annotation { "Name" : "Amount (% of the removable web)" }
        isReal(definition.lightening, SW_PCT_BOUNDS);

        annotation { "Name" : "Spokes" }
        isInteger(definition.spokes, SW_SPOKE_BOUNDS);

        annotation { "Name" : "Minimum spoke width" }
        isLength(definition.spokeWidth, SW_WIDTH_BOUNDS);

        annotation { "Name" : "Spoke style" }
        definition.spokeStyle is SpokeStyle;
        if (definition.spokeStyle == SpokeStyle.Y_SPLIT)
        {
            annotation { "Name" : "Stem width (before the fork)" }
            isLength(definition.stemWidth, SW_WIDTH_BOUNDS);
            annotation { "Name" : "Fork position (% from hub to rim)" }
            isReal(definition.splitPct, SW_SPLIT_BOUNDS);
            annotation { "Name" : "Fork spread (% of the gap to the next spoke)" }
            isReal(definition.spreadPct, SW_SPREAD_BOUNDS);
        }

        annotation { "Name" : "Minimum rim (below the tooth roots)" }
        isLength(definition.rimWidth, SW_RIM_BOUNDS);

        annotation { "Name" : "Window corner radius" }
        isLength(definition.windowRadius, SW_CORNER_BOUNDS);

        annotation { "Name" : "Spoke angle" }
        isAngle(definition.spokeAngle, ANGLE_360_ZERO_DEFAULT_BOUNDS);

        annotation { "Name" : "Through all", "Default" : true }
        definition.throughAll is boolean;
        if (!definition.throughAll)
        {
            annotation { "Name" : "Cut depth (into the part from the face)" }
            isLength(definition.depth, SW_DEPTH_BOUNDS);
        }
    }
    {
        if (size(evaluateQuery(context, definition.face)) != 1)
            throw regenError("Pick one flat face of the gear", ["face"]);
        const facePlane = evPlane(context, { "face" : definition.face });
        const normal = facePlane.normal;                                 // points out of the part
        const body = qOwnerBody(definition.face);

        // ---- axis ----
        var c = undefined;
        if (size(evaluateQuery(context, definition.center)) > 0)
        {
            const mc = evaluateQuery(context, qBodyType(definition.center, BodyType.MATE_CONNECTOR));
            if (size(mc) > 0)
                c = evMateConnector(context, { "mateConnector" : mc[0] }).origin;
            else if (size(evaluateQuery(context, qEntityFilter(definition.center, EntityType.VERTEX))) > 0)
                c = evVertexPoint(context, { "vertex" : definition.center });
            else
                c = evCurveDefinition(context, { "edge" : definition.center }).coordSystem.origin;
        }
        else
        {
            var best = undefined;
            for (var e in evaluateQuery(context, qGeometry(qAdjacent(definition.face, AdjacencyType.EDGE, EntityType.EDGE), GeometryType.CIRCLE)))
            {
                const cd = evCurveDefinition(context, { "edge" : e });
                if (best == undefined || cd.radius < best.radius)
                    best = cd;
            }
            if (best == undefined)
                throw regenError("No circle (bore) on that face: pick the centre", ["center"]);
            c = best.coordSystem.origin;
        }
        c = project(facePlane, c);                                       // onto the face plane

        // ---- tooth roots: nearest approach of the outer edges ----
        var ds = [];
        for (var e in evaluateQuery(context, qAdjacent(definition.face, AdjacencyType.EDGE, EntityType.EDGE)))
            ds = append(ds, evDistance(context, { "side0" : e, "side1" : c }).distance);
        var tipR = 0 * meter;
        for (var d in ds)
            tipR = max(tipR, d);
        var rootR = tipR;
        for (var d in ds)
            if (d > 0.6 * tipR)
                rootR = min(rootR, d);

        // ---- window layout (same maths as the Cycloid gear Lightweight option) ----
        const L = min(definition.lightening, 100) / 100;
        const n = definition.spokes;
        const pitch = 2 * PI / n;                                        // radians
        const Rr = rootR - definition.rimWidth;                          // inside of the rim
        const Rh = definition.hubDiameter / 2;
        const w = definition.spokeWidth;
        if (L <= 0)
            return;
        if (Rr - Rh < 1.5 * millimeter)
            throw regenError("No room between the hub and the rim (roots at R" ~ roundToPrecision(rootR / millimeter, 2) ~ " mm)", ["hubDiameter", "rimWidth"]);
        const widthMid = (Rr + Rh) / 2 * pitch - w;
        if (widthMid < 1.5 * millimeter)
            throw regenError("Spokes too wide or too many for this wheel", ["spokes", "spokeWidth"]);
        const delta = (1 - L) * 0.5 * min(Rr - Rh, widthMid) * 0.95;    // inset of every window edge
        const hw = w / 2 + delta;
        const r1 = Rr - delta;
        var r0 = Rh + delta;
        r0 = max(r0, hw / sin((pitch - 0.06) / 2 * radian));           // keep a gap between spokes at the hub
        if (r1 - r0 < 0.8 * millimeter)
            return;

        // ---- sketch + cut ----
        const big = 1 * meter;
        const startOffset = definition.throughAll ? big / 2 : 0.5 * millimeter;
        const cutDepth = definition.throughAll ? big : definition.depth + 0.5 * millimeter;
        const pl = plane(c + normal * startOffset, -normal, facePlane.x);
        const a0ff = definition.spokeAngle / radian;
        if (definition.spokeStyle == SpokeStyle.Y_SPLIT)
        {
            // Y spokes: ring between hub and rim, minus the spoke shapes (a stem that forks into two arms) = the windows.
            const shw = max(definition.stemWidth / 2 + delta, hw);       // stem half width (never thinner than an arm)
            r0 = max(r0, shw / sin((pitch - 0.06) / 2 * radian));
            if (r1 - r0 < 2 * millimeter)
                return;
            const rs = r0 + (r1 - r0) * definition.splitPct / 100;      // where each spoke forks
            const alpha = pitch / 2 * definition.spreadPct / 100;        // arm ends sit +-alpha either side of the stem
            const skR = newSketchOnPlane(context, id + "ringSketch", { "sketchPlane" : pl });
            skCircle(skR, "outer", { "center" : vector(0, 0) * meter, "radius" : r1 });
            skCircle(skR, "inner", { "center" : vector(0, 0) * meter, "radius" : r0 });
            skSolve(skR);
            opExtrude(context, id + "tools", { "entities" : qSketchRegion(id + "ringSketch", true), "direction" : -normal,
                        "endBound" : BoundingType.BLIND, "endDepth" : cutDepth });
            const skS = newSketchOnPlane(context, id + "spokeSketch", { "sketchPlane" : pl });
            for (var i = 0; i < n; i += 1)
            {
                const th = a0ff + i * pitch;
                const fork = swPolar(rs, th);
                swBar(skS, "s" ~ i, swPolar(r0 * 0.3, th), swPolar(rs + hw, th), shw);
                swBar(skS, "a" ~ i, fork, swPolar(r1 + 2 * hw + 1 * millimeter, th + alpha), hw);
                swBar(skS, "b" ~ i, fork, swPolar(r1 + 2 * hw + 1 * millimeter, th - alpha), hw);
            }
            skSolve(skS);
            opExtrude(context, id + "bars", { "entities" : qSketchRegion(id + "spokeSketch"), "direction" : -normal,
                        "endBound" : BoundingType.BLIND, "endDepth" : cutDepth });
            opBoolean(context, id + "windows", { "tools" : qCreatedBy(id + "bars", EntityType.BODY), "targets" : qCreatedBy(id + "tools", EntityType.BODY),
                        "operationType" : BooleanOperationType.SUBTRACTION });
            const corners = qParallelEdges(qOwnedByBody(qCreatedBy(id + "tools", EntityType.BODY), EntityType.EDGE), normal);
            var rf = min(definition.windowRadius, 0.45 * (r1 - r0));
            var rounded = false;
            var tries = 0;
            while (!rounded && rf > 0.2 * millimeter)
            {
                try silent
                {
                    opFillet(context, id + ("round" ~ tries), { "entities" : corners, "radius" : rf });
                    rounded = true;
                }
                rf = rf / 2;                                              // small fork windows: try a smaller round
                tries += 1;
            }
            const before = evVolume(context, { "entities" : body });
            opBoolean(context, id + "cut", { "tools" : qCreatedBy(id + "tools", EntityType.BODY), "targets" : body,
                        "operationType" : BooleanOperationType.SUBTRACTION });
            opDeleteBodies(context, id + "deleteSketch", { "entities" : qUnion([qCreatedBy(id + "ringSketch", EntityType.BODY), qCreatedBy(id + "spokeSketch", EntityType.BODY)]) });
            const after = evVolume(context, { "entities" : body });
            reportFeatureInfo(context, id, "Y spokes: roots at Ø" ~ roundToPrecision(2 * rootR / millimeter, 2) ~ " mm; web Ø" ~
                    roundToPrecision(2 * r0 / millimeter, 1) ~ "–" ~ roundToPrecision(2 * r1 / millimeter, 1) ~ " mm, fork at Ø" ~
                    roundToPrecision(2 * rs / millimeter, 1) ~ " mm; " ~ roundToPrecision((before - after) / before * 100, 0) ~ "% of the part removed");
            return;
        }
        const sk = newSketchOnPlane(context, id + "sketch", { "sketchPlane" : pl });
        var minChord = 1e9 * millimeter;
        for (var i = 0; i < n; i += 1)
        {
            const a0 = a0ff + i * pitch;
            const a1 = a0ff + (i + 1) * pitch;
            const s0 = a0 + asin(hw / r0) / radian;
            const s1 = a0 + asin(hw / r1) / radian;
            const e0 = a1 - asin(hw / r0) / radian;
            const e1 = a1 - asin(hw / r1) / radian;
            minChord = min(minChord, r0 * (e0 - s0));
            const tag = "w" ~ i;
            skLineSegment(sk, tag ~ "a", { "start" : swPolar(r0, s0), "end" : swPolar(r1, s1) });
            skArc(sk, tag ~ "b", { "start" : swPolar(r1, s1), "mid" : swPolar(r1, (s1 + e1) / 2), "end" : swPolar(r1, e1) });
            skLineSegment(sk, tag ~ "c", { "start" : swPolar(r1, e1), "end" : swPolar(r0, e0) });
            skArc(sk, tag ~ "d", { "start" : swPolar(r0, e0), "mid" : swPolar(r0, (s0 + e0) / 2), "end" : swPolar(r0, s0) });
        }
        skSolve(sk);
        opExtrude(context, id + "tools", { "entities" : qSketchRegion(id + "sketch"), "direction" : -normal,
                    "endBound" : BoundingType.BLIND, "endDepth" : cutDepth });
        const rf = min(definition.windowRadius, min(0.45 * (r1 - r0), 0.45 * minChord));
        if (rf > 0.05 * millimeter)
        {
            try silent
            {
                opFillet(context, id + "round", { "entities" : qParallelEdges(qCreatedBy(id + "tools", EntityType.EDGE), normal), "radius" : rf });
            }
        }
        const before = evVolume(context, { "entities" : body });
        opBoolean(context, id + "cut", { "tools" : qCreatedBy(id + "tools", EntityType.BODY), "targets" : body,
                    "operationType" : BooleanOperationType.SUBTRACTION });
        opDeleteBodies(context, id + "deleteSketch", { "entities" : qCreatedBy(id + "sketch", EntityType.BODY) });
        const after = evVolume(context, { "entities" : body });
        reportFeatureInfo(context, id, "Roots at Ø" ~ roundToPrecision(2 * rootR / millimeter, 2) ~ " mm; windows Ø" ~
                roundToPrecision(2 * r0 / millimeter, 1) ~ "–" ~ roundToPrecision(2 * r1 / millimeter, 1) ~ " mm; " ~
                roundToPrecision((before - after) / before * 100, 0) ~ "% of the part removed");
    }, { "hubDiameter" : 20 * millimeter, "lightening" : 90, "spokes" : 5, "spokeWidth" : 2.4 * millimeter,
         "rimWidth" : 2.5 * millimeter, "windowRadius" : 2 * millimeter, "spokeAngle" : 0 * degree, "throughAll" : true,
         "depth" : 5 * millimeter, "spokeStyle" : SpokeStyle.STRAIGHT, "stemWidth" : 3.6 * millimeter, "splitPct" : 45,
         "spreadPct" : 50 });

// one straight bar from a to b, half width hw, as a closed rectangle in the sketch
function swBar(sk is Sketch, tag is string, a is Vector, b is Vector, hw is ValueWithUnits)
{
    const d = (b - a) / norm(b - a);
    const p = vector(-d[1], d[0]) * hw;
    skLineSegment(sk, tag ~ "1", { "start" : a + p, "end" : b + p });
    skLineSegment(sk, tag ~ "2", { "start" : b + p, "end" : b - p });
    skLineSegment(sk, tag ~ "3", { "start" : b - p, "end" : a - p });
    skLineSegment(sk, tag ~ "4", { "start" : a - p, "end" : a + p });
}

function swPolar(r is ValueWithUnits, a is number) returns Vector
{
    return vector(r * cos(a * radian), r * sin(a * radian));
}

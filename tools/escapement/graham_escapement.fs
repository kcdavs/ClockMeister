// Graham (deadbeat) escapement: escape wheel + anchor pallets.
// Paste everything below the two header lines Onshape puts in a new Feature Studio
// ("FeatureScript ####;" and the import of onshape/std/common.fs).
//
// Geometry matches tools/escapement/escapement.html in the clock-website repo:
//  - wheel centre at the sketch origin, anchor pivot straight above it at the centre distance
//  - wheel turns clockwise (seen from the front)
//  - pallet span (teeth, x.5) sets the wheel radius: R = C·cos(span·pitch/2) (tangent construction)
//  - pallets are arcs about the pivot; the impulse face spans "impulse angle" at the pivot
//  - pallet width = half a tooth space minus the drop
//  - "pallet depth offset" moves both pallets deeper into the wheel (this is what makes the lock)
//  - "beat offset" turns the pallets against the anchor centre line (0 = in beat)
// Defaults = "30 teeth fine-tuned (same size)" from the designer.
//
// Makes the escape wheel (with its bore) and the pallets only. The escape pinion, hub and anchor body are
// separate steps in the part studio (Cycloid gear feature, sketches, extrudes, booleans).

export enum GEAnchorBody
{
    annotation { "Name" : "Pallets only" }
    PALLETS,
    annotation { "Name" : "Pallets + simple arms and hub" }
    SIMPLE
}

const GE_TEETH = { (unitless) : [6, 30, 300] } as IntegerBoundSpec;
const GE_SPAN = { (unitless) : [1.5, 8.5, 100] } as RealBoundSpec;
const GE_CD = { (millimeter) : [5, 60, 2000] } as LengthBoundSpec;
const GE_DEPTH = { (millimeter) : [0.3, 7, 200] } as LengthBoundSpec;
const GE_TIP = { (millimeter) : [0, 0.45, 10] } as LengthBoundSpec;
const GE_PROUND = { (millimeter) : [0, 0.2, 10] } as LengthBoundSpec;
const GE_LOCKLEAN = { (unitless) : [-30, 10, 60] } as RealBoundSpec;
const GE_BACKLEAN = { (unitless) : [-30, 20, 80] } as RealBoundSpec;
const GE_IMPULSE = { (unitless) : [0.05, 1.6, 20] } as RealBoundSpec;
const GE_DROP = { (unitless) : [0.05, 2, 30] } as RealBoundSpec;
const GE_DEPTHOFF = { (unitless) : [-10, 0.65, 10] } as RealBoundSpec;
const GE_BEAT = { (unitless) : [-10, 0, 10] } as RealBoundSpec;
const GE_PLEN = { (unitless) : [1, 9, 60] } as RealBoundSpec;
const GE_WTHICK = { (millimeter) : [0.2, 4, 200] } as LengthBoundSpec;
const GE_PTHICK = { (millimeter) : [0.2, 7, 200] } as LengthBoundSpec;
const GE_WBORE = { (millimeter) : [0, 3.4, 100] } as LengthBoundSpec;
const GE_ABORE = { (millimeter) : [0, 3.34, 100] } as LengthBoundSpec;
const GE_HUB = { (millimeter) : [0.5, 5, 100] } as LengthBoundSpec;
const GE_ARM = { (millimeter) : [0.5, 5, 100] } as LengthBoundSpec;

annotation { "Feature Type Name" : "Graham escapement",
             "Feature Type Description" : "Escape wheel and anchor pallets for a Graham deadbeat escapement" }
export const grahamEscapement = defineFeature(function(context is Context, id is Id, definition is map)
    precondition
    {
        annotation { "Name" : "Wheel centre (mate connector, optional; default = origin, Front plane)",
                     "Filter" : BodyType.MATE_CONNECTOR, "MaxNumberOfPicks" : 1 }
        definition.location is Query;

        annotation { "Name" : "Make escape wheel", "Default" : true }
        definition.makeWheel is boolean;

        annotation { "Name" : "Make anchor", "Default" : true }
        definition.makeAnchor is boolean;

        annotation { "Group Name" : "Wheel", "Collapsed By Default" : false }
        {
            annotation { "Name" : "Teeth" }
            isInteger(definition.teeth, GE_TEETH);

            annotation { "Name" : "Centre distance (wheel to pivot)" }
            isLength(definition.centreDistance, GE_CD);

            annotation { "Name" : "Pallet span (teeth, whole + 1/2)" }
            isReal(definition.span, GE_SPAN);

            annotation { "Name" : "Tooth depth" }
            isLength(definition.toothDepth, GE_DEPTH);

            annotation { "Name" : "Tooth tip round (radius)" }
            isLength(definition.tipRound, GE_TIP);

            annotation { "Name" : "Locking-face lean (deg, forward from radial)" }
            isReal(definition.lockLean, GE_LOCKLEAN);

            annotation { "Name" : "Back-face lean (deg; bigger = fatter tooth)" }
            isReal(definition.backLean, GE_BACKLEAN);

            annotation { "Name" : "Wheel thickness" }
            isLength(definition.wheelThickness, GE_WTHICK);

            annotation { "Name" : "Wheel bore (diameter, 0 = none)" }
            isLength(definition.wheelBore, GE_WBORE);
        }

        annotation { "Group Name" : "Anchor", "Collapsed By Default" : false }
        {
            annotation { "Name" : "Impulse angle (deg at the pivot)" }
            isReal(definition.impulse, GE_IMPULSE);

            annotation { "Name" : "Drop (deg of wheel)" }
            isReal(definition.drop, GE_DROP);

            annotation { "Name" : "Pallet depth offset (deg; sets the lock)" }
            isReal(definition.depthOff, GE_DEPTHOFF);

            annotation { "Name" : "Beat offset (deg; 0 = in beat)" }
            isReal(definition.beatOff, GE_BEAT);

            annotation { "Name" : "Pallet corner round (radius)" }
            isLength(definition.palletRound, GE_PROUND);

            annotation { "Name" : "Pallet length (deg about the pivot)" }
            isReal(definition.palletLength, GE_PLEN);

            annotation { "Name" : "Pallet thickness" }
            isLength(definition.palletThickness, GE_PTHICK);

            annotation { "Name" : "Existing anchor to retrofit (optional: its old pallet tips are cut off and replaced)",
                         "Filter" : EntityType.BODY && BodyType.SOLID, "MaxNumberOfPicks" : 1 }
            definition.retrofit is Query;

            annotation { "Name" : "Anchor body (when not retrofitting)" }
            definition.anchorBody is GEAnchorBody;

            if (definition.anchorBody == GEAnchorBody.SIMPLE)
            {
                annotation { "Name" : "Hub radius" }
                isLength(definition.hubRadius, GE_HUB);

                annotation { "Name" : "Arm width" }
                isLength(definition.armWidth, GE_ARM);

                annotation { "Name" : "Anchor bore (diameter, 0 = none)" }
                isLength(definition.anchorBore, GE_ABORE);
            }
        }
    }
    {
        // ---------------------------------------------------------------- plane
        var pl = plane(vector(0, 0, 0) * meter, vector(0, -1, 0), vector(1, 0, 0)); // Front plane, x = X, y = Z
        if (!isQueryEmpty(context, definition.location))
        {
            const cs = evMateConnector(context, { "mateConnector" : definition.location });
            pl = plane(cs.origin, cs.zAxis, cs.xAxis);
        }

        // ---------------------------------------------------------------- numbers (mm and degrees)
        const N = definition.teeth;
        const C = definition.centreDistance / millimeter;
        const pitch = 360 / N;
        const halfSpan = definition.span * pitch / 2;
        if (halfSpan >= 89)
            throw regenError("Pallet span is too wide for this many teeth.");
        if (abs(definition.span - floor(definition.span) - 0.5) > 1e-6)
            reportFeatureWarning(context, id, "Pallet span should be a whole number + 1/2 (e.g. 8.5), or the pallets won't alternate.");
        const R = C * cosd(halfSpan);          // wheel tip radius
        const Rm = C * sind(halfSpan);         // pallet mean radius about the pivot
        const depth = definition.toothDepth / millimeter;
        const Rr = R - depth;                  // root radius
        if (Rr <= 0.5)
            throw regenError("Tooth depth is deeper than the wheel.");
        const rt = min(definition.tipRound / millimeter, depth / 3);
        const th0 = 90 - halfSpan;             // tangent-line angle at the pivot, from straight down

        // ---------------------------------------------------------------- escape wheel
        if (definition.makeWheel)
        {
            const lf = definition.lockLean;
            const lb = definition.backLean;
            const c = vector(0, R - rt);
            const uf = vector(sind(lf), cosd(lf));
            const nf = vector(cosd(lf), -sind(lf));
            const ub = vector(sind(lb), cosd(lb));
            const nb = vector(-cosd(lb), sind(lb));
            const tf = c + nf * rt;
            const tb = c + nb * rt;
            const rootF = toRoot(tf, uf, Rr);
            const rootB = toRoot(tb, ub, Rr);
            const aF = clockAngle(rootF);
            const aB = clockAngle(rootB);
            if (aB >= aF)
                throw regenError("Tooth faces cross: make the back face lean more than the locking face.");
            if (aB + pitch <= aF + 0.2)
                throw regenError("Teeth are wider than the tooth spacing.");
            const tipMidAngle = ((180 - lb) + (-lf)) / 2;       // math angle about the tip centre
            const tipMid = c + vector(cosd(tipMidAngle), sind(tipMidAngle)) * rt;
            const rootMid = fromClock(Rr, (aF + aB + pitch) / 2);

            const sk = newSketchOnPlane(context, id + "wheelSketch", { "sketchPlane" : pl });
            for (var k = 0; k < N; k += 1)
            {
                const a = k * pitch;
                const name = "t" ~ k;
                skLineSegment(sk, name ~ "b", { "start" : mm2(rotClock(rootB, a)), "end" : mm2(rotClock(tb, a)) });
                if (rt > 1e-4)
                    skArc(sk, name ~ "tip", { "start" : mm2(rotClock(tb, a)), "mid" : mm2(rotClock(tipMid, a)), "end" : mm2(rotClock(tf, a)) });
                skLineSegment(sk, name ~ "f", { "start" : mm2(rotClock(tf, a)), "end" : mm2(rotClock(rootF, a)) });
                skArc(sk, name ~ "root", { "start" : mm2(rotClock(rootF, a)), "mid" : mm2(rotClock(rootMid, a)),
                            "end" : mm2(rotClock(rootB, a + pitch)) });
            }
            skSolve(sk);
            opExtrude(context, id + "wheel", {
                        "entities" : qSketchRegion(id + "wheelSketch"),
                        "direction" : pl.normal,
                        "endBound" : BoundingType.BLIND,
                        "endDepth" : definition.wheelThickness });
            const wheelBody = solids(id + "wheel");
            boreHole(context, id + "wheelBore", pl, vector(0, 0), definition.wheelBore, definition.wheelThickness, wheelBody);
            opMateConnector(context, id + "wheelMC", {
                        "coordSystem" : coordSystem(pl.origin, pl.x, pl.normal),
                        "owner" : wheelBody });
            setProperty(context, { "entities" : wheelBody, "propertyType" : PropertyType.NAME, "value" : "Esc Wheel" });
        }

        // ---------------------------------------------------------------- anchor pallets
        const w = R * (pitch / 2 - definition.drop) * PI / 180;     // pallet width (mm)
        if (definition.makeAnchor)
        {
            if (w <= 0.2)
                throw regenError("Drop is too big: the pallets would have no width.");
            const ri = Rm - w / 2;
            const ro = Rm + w / 2;
            const d = definition.impulse;
            const E = definition.palletLength;
            const gR = th0 - definition.depthOff + definition.beatOff;
            const gL = th0 - definition.depthOff - definition.beatOff;
            const thick = definition.palletThickness;
            const pr = definition.palletRound / millimeter;
            const pivot = vector(0, C);

            // right pallet (+x): locks on its inner arc. corners: A = locking, B = discharging
            const rA = palletPt(C, ri, gR + d / 2, 1);
            const rB = palletPt(C, ro, gR - d / 2, 1);
            // left pallet (-x): locks on its outer arc
            const lA = palletPt(C, ro, gL + d / 2, -1);
            const lB = palletPt(C, ri, gL - d / 2, -1);

            makePallet(context, id + "palletR", pl, thick,
                    rA, rB,
                    palletPt(C, ro, (gR - d / 2 + gR + d / 2 + E) / 2, 1), palletPt(C, ro, gR + d / 2 + E, 1),
                    palletPt(C, ri, gR + d / 2 + E, 1), palletPt(C, ri, gR + d / 2 + E / 2, 1));
            makePallet(context, id + "palletL", pl, thick,
                    lA, lB,
                    palletPt(C, ri, (gL - d / 2 + gL + d / 2 + E) / 2, -1), palletPt(C, ri, gL + d / 2 + E, -1),
                    palletPt(C, ro, gL + d / 2 + E, -1), palletPt(C, ro, gL + d / 2 + E / 2, -1));

            if (pr > 1e-4)
            {
                var corners = [];
                for (var p in [rA, rB])
                    corners = append(corners, qContainsPoint(qCreatedBy(id + "palletR", EntityType.EDGE), midDepth(pl, p, thick)));
                for (var p in [lA, lB])
                    corners = append(corners, qContainsPoint(qCreatedBy(id + "palletL", EntityType.EDGE), midDepth(pl, p, thick)));
                opFillet(context, id + "palletRound", { "entities" : qUnion(corners), "radius" : pr * millimeter });
            }

            var anchorBodies = qUnion([solids(id + "palletR"), solids(id + "palletL")]);
            if (!isQueryEmpty(context, definition.retrofit))
            {
                // cut the old tips: an annular band around each pallet, a little wider than the new one,
                // from well inside the tip out to the far end of the new pallet; then join the new pallets on
                cutZone(context, id + "cutR", pl, thick, C, ri - 1, ro + 1, gR - 10, gR + d / 2 + E - 0.3, 1, definition.retrofit);
                cutZone(context, id + "cutL", pl, thick, C, ri - 1, ro + 1, gL - 10, gL + d / 2 + E - 0.3, -1, definition.retrofit);
                opBoolean(context, id + "retrofitJoin", {
                            "tools" : qUnion([definition.retrofit, anchorBodies]),
                            "operationType" : BooleanOperationType.UNION });
                anchorBodies = definition.retrofit;
            }
            else if (definition.anchorBody == GEAnchorBody.SIMPLE)
            {
                const armW = definition.armWidth / millimeter;
                // each arm runs from the pivot out to the far end of its pallet, overlapping it by 0.5 mm
                const shift = (armW / 2 - 0.5) / Rm * 180 / PI;
                makeArm(context, id + "armR", pl, thick, C, ro, gR + d / 2 + E + shift, armW, 1);
                makeArm(context, id + "armL", pl, thick, C, ro, gL + d / 2 + E + shift, armW, -1);
                const hubSk = newSketchOnPlane(context, id + "hubSketch", { "sketchPlane" : pl });
                skCircle(hubSk, "hub", { "center" : mm2(pivot), "radius" : definition.hubRadius });
                skSolve(hubSk);
                opExtrude(context, id + "hub", {
                            "entities" : qSketchRegion(id + "hubSketch"),
                            "direction" : pl.normal,
                            "endBound" : BoundingType.BLIND,
                            "endDepth" : thick });
                opBoolean(context, id + "anchorUnion", {
                            "tools" : qUnion([anchorBodies, solids(id + "armR"), solids(id + "armL"),
                                        solids(id + "hub")]),
                            "operationType" : BooleanOperationType.UNION });
                anchorBodies = qUnion([solids(id + "palletR"), solids(id + "palletL"),
                            solids(id + "armR"), solids(id + "armL"),
                            solids(id + "hub")]);
                boreHole(context, id + "anchorBore", pl, pivot, definition.anchorBore, thick, anchorBodies);
                setProperty(context, { "entities" : anchorBodies, "propertyType" : PropertyType.NAME, "value" : "Esc Pallet" });
            }
            opMateConnector(context, id + "pivotMC", {
                        "coordSystem" : coordSystem(planeToWorld(pl, mm2(pivot)), pl.x, pl.normal),
                        "owner" : qNthElement(anchorBodies, 0) });
        }

        // ---------------------------------------------------------------- tidy up + report
        opDeleteBodies(context, id + "deleteSketches", {
                    "entities" : qSketchFilter(qCreatedBy(id, EntityType.BODY), SketchObject.YES) });
        const L2 = (Rm - w / 2) ^ 2 + (Rm + w / 2) ^ 2 - 2 * (Rm - w / 2) * (Rm + w / 2) * cosd(definition.impulse);
        const impulseCircle = 2 * (Rm - w / 2) * (Rm + w / 2) * sind(definition.impulse) / sqrt(L2);
        reportFeatureInfo(context, id, "Wheel tip Ø " ~ r3(2 * R) ~ " mm, root Ø " ~ r3(2 * Rr) ~ " mm, pallet radius " ~ r3(Rm)
                    ~ " mm, pallet width " ~ r3(w) ~ " mm, impulse circle Ø " ~ r3(impulseCircle) ~ " mm");
    });

// ---------------------------------------------------------------- helpers (plain numbers: mm and degrees)
/** solid bodies created by a sub-feature (its sketch lives under the same id, so filter it out) */
function solids(subId is Id) returns Query { return qBodyType(qCreatedBy(subId, EntityType.BODY), BodyType.SOLID); }

function sind(a is number) returns number { return sin(a * degree); }
function cosd(a is number) returns number { return cos(a * degree); }
function r3(x is number) returns string { return toString(round(x * 1000) / 1000); }
function mm2(p is Vector) returns Vector { return vector(p[0], p[1]) * millimeter; }

/** angle in degrees, clockwise from +y */
function clockAngle(p is Vector) returns number { return atan2(p[0], p[1]) / degree; }

function fromClock(r is number, a is number) returns Vector { return vector(r * sind(a), r * cosd(a)); }

/** rotate clockwise by a degrees about the wheel centre */
function rotClock(p is Vector, a is number) returns Vector
{
    return vector(p[0] * cosd(a) + p[1] * sind(a), -p[0] * sind(a) + p[1] * cosd(a));
}

/** walk from t back along -u until the root circle */
function toRoot(t is Vector, u is Vector, Rr is number) returns Vector
{
    const tu = dot(t, u);
    const disc = tu * tu - dot(t, t) + Rr * Rr;
    if (disc < 0)
        throw regenError("A tooth face leans so far it never reaches the root circle.");
    return t - u * (tu - sqrt(disc));
}

/** point at radius r about the pivot (0, C), angle g from straight down; side +1 = right, -1 = left */
function palletPt(C is number, r is number, g is number, side is number) returns Vector
{
    return vector(side * r * sind(g), C - r * cosd(g));
}

/** a point on the vertical edge through sketch point p, half way through the thickness */
function midDepth(pl is Plane, p is Vector, thick is ValueWithUnits) returns Vector
{
    return planeToWorld(pl, mm2(p)) + pl.normal * (thick / 2);
}

/** pallet outline: A (locking corner) -> B (discharging corner) -> arc -> end -> arc back to A */
function makePallet(context is Context, id is Id, pl is Plane, thick is ValueWithUnits,
    A is Vector, B is Vector, arc1Mid is Vector, arc1End is Vector, arc2Start is Vector, arc2Mid is Vector)
{
    const sketchId = id + "Sketch";
    const sk = newSketchOnPlane(context, sketchId, { "sketchPlane" : pl });
    skLineSegment(sk, "impulse", { "start" : mm2(A), "end" : mm2(B) });
    skArc(sk, "arc1", { "start" : mm2(B), "mid" : mm2(arc1Mid), "end" : mm2(arc1End) });
    skLineSegment(sk, "end", { "start" : mm2(arc1End), "end" : mm2(arc2Start) });
    skArc(sk, "arc2", { "start" : mm2(arc2Start), "mid" : mm2(arc2Mid), "end" : mm2(A) });
    skSolve(sk);
    opExtrude(context, id, {
                "entities" : qSketchRegion(sketchId),
                "direction" : pl.normal,
                "endBound" : BoundingType.BLIND,
                "endDepth" : thick });
}

/** straight arm from the pivot out to radius r at angle g */
function makeArm(context is Context, id is Id, pl is Plane, thick is ValueWithUnits,
    C is number, r is number, g is number, armW is number, side is number)
{
    const p0 = vector(0, C);
    const p1 = palletPt(C, r, g, side);
    const u = (p1 - p0) / norm(p1 - p0);
    const n = vector(-u[1], u[0]) * (armW / 2);
    const sketchId = id + "Sketch";
    const sk = newSketchOnPlane(context, sketchId, { "sketchPlane" : pl });
    skPolyline(sk, "arm", { "points" : [mm2(p0 + n), mm2(p1 + n), mm2(p1 - n), mm2(p0 - n), mm2(p0 + n)] });
    skSolve(sk);
    opExtrude(context, id, {
                "entities" : qSketchRegion(sketchId),
                "direction" : pl.normal,
                "endBound" : BoundingType.BLIND,
                "endDepth" : thick });
}

/** remove an annular sector (radii r0..r1 about the pivot, angles g0..g1 from straight down) through the pallet thickness */
function cutZone(context is Context, id is Id, pl is Plane, thick is ValueWithUnits, C is number,
    r0 is number, r1 is number, g0 is number, g1 is number, side is number, target is Query)
{
    const sketchPlane = plane(pl.origin - pl.normal * millimeter, pl.normal, pl.x);   // start 1 mm in front
    const sketchId = id + "Sketch";
    const sk = newSketchOnPlane(context, sketchId, { "sketchPlane" : sketchPlane });
    const gm = (g0 + g1) / 2;
    skLineSegment(sk, "a", { "start" : mm2(palletPt(C, r0, g0, side)), "end" : mm2(palletPt(C, r1, g0, side)) });
    skArc(sk, "b", { "start" : mm2(palletPt(C, r1, g0, side)), "mid" : mm2(palletPt(C, r1, gm, side)), "end" : mm2(palletPt(C, r1, g1, side)) });
    skLineSegment(sk, "c", { "start" : mm2(palletPt(C, r1, g1, side)), "end" : mm2(palletPt(C, r0, g1, side)) });
    skArc(sk, "d", { "start" : mm2(palletPt(C, r0, g1, side)), "mid" : mm2(palletPt(C, r0, gm, side)), "end" : mm2(palletPt(C, r0, g0, side)) });
    skSolve(sk);
    opExtrude(context, id, {
                "entities" : qSketchRegion(sketchId),
                "direction" : pl.normal,
                "endBound" : BoundingType.BLIND,
                "endDepth" : thick + 2 * millimeter });
    opBoolean(context, id + "cut", { "tools" : solids(id), "targets" : target, "operationType" : BooleanOperationType.SUBTRACTION });
}

/** through-hole of diameter dia at sketch point p */
function boreHole(context is Context, id is Id, pl is Plane, p is Vector, dia is ValueWithUnits, thick is ValueWithUnits, target is Query)
{
    if (dia < 0.01 * millimeter)
        return;
    const c = planeToWorld(pl, mm2(p));
    fCylinder(context, id + "cyl", {
                "bottomCenter" : c - pl.normal * millimeter,
                "topCenter" : c + pl.normal * (thick + millimeter),
                "radius" : dia / 2 });
    opBoolean(context, id + "cut", {
                "tools" : qCreatedBy(id + "cyl", EntityType.BODY),
                "targets" : target,
                "operationType" : BooleanOperationType.SUBTRACTION });
}

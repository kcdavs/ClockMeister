FeatureScript 3132;
import(path : "onshape/std/common.fs", version : "3132.0");

// Cycloid gear + Clock arbor - clock wheels and pinions as solid parts.
//
// Tooth form (classic horological cycloidal gearing):
//   * Wheel: radial flanks below the pitch circle; addendum is a true epicycloid made by rolling a
//     circle of half the pinion's pitch radius around the wheel. That rolling circle is what makes the
//     pinion's flanks straight and radial, so the pair is conjugate.
//   * Pinion: radial flanks; tip is a semicircle ("round") or the BS 978 ogive.
//   * Designed for the clock-train direction: the wheel drives the pinion.
// Proportions follow BS 978-2 (pinion leaf 1.05 m, 1.25 m above 10 leaves; wheel tooth = half the pitch).
// Print allowances are in millimetres (not module multiples), because printer error does not shrink with
// the module: backlash is taken from the wheel teeth only (pinion leaves are the weak part, so they stay at
// standard thickness), tip clearance deepens the roots, and roots are full round by default.
// Simulation, 60/8 at module 1: standard proportions jam once printed flanks grow 0.15 mm; with 0.4 mm wheel
// backlash and 85 % wheel addendum it still runs at 0.15 mm growth (0.21 mm play left). Gears sit at the exact center distance m * (z1 + z2) / 2.
// Edge chamfer: off by default (one opChamfer around a 60-tooth outline took ~50 s); one size you pick (0.4 mm). (The old "Auto" mode that searched for the largest
// size was dropped: each try was a full chamfer operation and made big wheels slow.)

export enum GearRole
{
    annotation { "Name" : "Wheel (driving)" }
    WHEEL,
    annotation { "Name" : "Pinion (driven)" }
    PINION
}

export enum PinionTip
{
    annotation { "Name" : "Round (semicircle)" }
    ROUND,
    annotation { "Name" : "Ogival (BS 978)" }
    OGIVAL
}

export enum EdgeChamfer
{
    annotation { "Name" : "Auto (largest that fits)" }
    AUTO,
    annotation { "Name" : "Custom size" }
    CUSTOM,
    annotation { "Name" : "None" }
    NONE
}

const TEETH_BOUNDS = { (unitless) : [4, 60, 500] } as IntegerBoundSpec;
const LEAF_BOUNDS = { (unitless) : [4, 8, 500] } as IntegerBoundSpec;
const MODULE_BOUNDS = { (millimeter) : [0.1, 1, 100] } as LengthBoundSpec;
const BACKLASH_BOUNDS = { (millimeter) : [0, 0.4, 10] } as LengthBoundSpec;
const CLEAR_BOUNDS = { (millimeter) : [0, 0.35, 10] } as LengthBoundSpec;
const ZERO_BOUNDS = { (millimeter) : [0, 0, 100] } as LengthBoundSpec;
const DEPTH_BOUNDS = { (millimeter) : [0.01, 5, 1000] } as LengthBoundSpec;
const PINION_LENGTH_BOUNDS = { (millimeter) : [0.01, 20, 1000] } as LengthBoundSpec;
const CHAMFER_BOUNDS = { (millimeter) : [0, 0.4, 10] } as LengthBoundSpec;
const PCT_BOUNDS = { (unitless) : [50, 85, 100] } as RealBoundSpec;
const LW_PCT_BOUNDS = { (unitless) : [1, 60, 100] } as RealBoundSpec;
const LW_SPOKE_BOUNDS = { (unitless) : [3, 5, 24] } as IntegerBoundSpec;
const LW_SPOKEW_BOUNDS = { (millimeter) : [0.8, 2.4, 50] } as LengthBoundSpec;
const LW_RIM_BOUNDS = { (millimeter) : [0.8, 2.5, 50] } as LengthBoundSpec;
const LW_CORNER_BOUNDS = { (millimeter) : [0, 2, 50] } as LengthBoundSpec;

// ===================== feature: one gear =====================

annotation { "Feature Type Name" : "Cycloid gear",
             "Feature Name Template" : "#roleName #teeth T m#moduleText",
             "Feature Type Description" : "A clock wheel or pinion with true cycloidal teeth, as a solid part, with print allowances in mm." }
export const cycloidGear = defineFeature(function(context is Context, id is Id, definition is map)
    precondition
    {
        annotation { "Name" : "Gear", "UIHint" : UIHint.SHOW_LABEL }
        definition.role is GearRole;
        annotation { "Name" : "Teeth (this gear)" }
        isInteger(definition.teeth, TEETH_BOUNDS);
        annotation { "Name" : "Teeth on the mating gear" }
        isInteger(definition.mateTeeth, LEAF_BOUNDS);
        annotation { "Name" : "Module" }
        isLength(definition.module, MODULE_BOUNDS);
        if (definition.role == GearRole.WHEEL)
        {
            annotation { "Name" : "Addendum (% of the full pointed tooth)" }
            isReal(definition.addendumPct, PCT_BOUNDS);
            annotation { "Name" : "Backlash (taken from the wheel teeth; pinion leaves stay standard)" }
            isLength(definition.backlash, BACKLASH_BOUNDS);
        }
        else
        {
            annotation { "Name" : "Leaf tip" }
            definition.pinionTip is PinionTip;
        }
        allowancesPrecondition(definition);
        annotation { "Group Name" : "Body", "Collapsed By Default" : false }
        {
            annotation { "Name" : "Center (sketch point or mate connector)", "Filter" : EntityType.VERTEX || BodyType.MATE_CONNECTOR, "MaxNumberOfPicks" : 1 }
            definition.center is Query;
            annotation { "Name" : "Thickness" }
            isLength(definition.thickness, DEPTH_BOUNDS);
            annotation { "Name" : "Opposite direction", "UIHint" : UIHint.OPPOSITE_DIRECTION }
            definition.flip is boolean;
            annotation { "Name" : "Symmetric" }
            definition.symmetric is boolean;
            annotation { "Name" : "Center bore diameter (0 = none)" }
            isLength(definition.bore, ZERO_BOUNDS);
            annotation { "Name" : "Clocking angle" }
            isAngle(definition.clocking, ANGLE_360_ZERO_DEFAULT_BOUNDS);
            annotation { "Name" : "String drum on the front (for weight tests)" }
            definition.drum is boolean;
            if (definition.drum)
            {
                annotation { "Name" : "Drum diameter" }
                isLength(definition.drumDiameter, { (millimeter) : [1, 12, 500] } as LengthBoundSpec);
                annotation { "Name" : "Drum length" }
                isLength(definition.drumLength, { (millimeter) : [1, 8, 500] } as LengthBoundSpec);
            }
        }
        chamferPrecondition(definition);
        if (definition.role == GearRole.WHEEL)
        {
            lighteningPrecondition(definition);
        }
    }
    {
        const frame = gearFrame(context, definition.center, definition.flip);
        var origin = frame.origin;
        if (definition.symmetric)
            origin = origin - frame.normal * definition.thickness / 2;
        const spec = {
                "role" : definition.role, "teeth" : definition.teeth, "mateTeeth" : definition.mateTeeth, "module" : definition.module,
                "addendumPct" : definition.role == GearRole.WHEEL ? definition.addendumPct : 85,
                "pinionTip" : definition.role == GearRole.PINION ? definition.pinionTip : PinionTip.ROUND,
                "clocking" : definition.clocking };
        const g = makeGear(context, id + "gear", spec, definition, origin, frame.normal, frame.xAxis, definition.thickness, definition.bore, true, true);
        var body = g.body;
        var removed = 0;
        if (definition.role == GearRole.WHEEL)
        {
            var hubR = max(definition.bore / 2 + 2.4 * millimeter, max(4 * millimeter, 0.15 * g.info.rootRadius));
            if (definition.drum)
                hubR = max(hubR, definition.drumDiameter / 2 + 1 * millimeter);
            removed = lightenWheel(context, id + "lighten", g.body, origin, frame.normal, frame.xAxis, definition.thickness,
                    g.info.rootRadius, definition.module, hubR, definition);
        }
        if (definition.drum)
        {
            if (definition.drumDiameter / 2 >= g.info.rootRadius)
                throw regenError("Drum is wider than the gear's root circle", ["drumDiameter"]);
            const n = frame.normal;
            const top = origin + n * definition.thickness;
            fCylinder(context, id + "drumBody", { "bottomCenter" : top - n * 0.01 * millimeter, "topCenter" : top + n * definition.drumLength, "radius" : definition.drumDiameter / 2 });
            opBoolean(context, id + "drumJoin", { "tools" : qUnion([g.body, qCreatedBy(id + "drumBody", EntityType.BODY)]), "operationType" : BooleanOperationType.UNION });
            body = qUnion([g.body, qCreatedBy(id + "drumJoin", EntityType.BODY)]);
            // cross hole to tie the string, and the bore carried through the drum
            const mid = top + n * definition.drumLength / 2;
            var tools = [];
            fCylinder(context, id + "stringHole", { "bottomCenter" : mid - frame.xAxis * definition.drumDiameter, "topCenter" : mid + frame.xAxis * definition.drumDiameter, "radius" : 0.75 * millimeter });
            tools = append(tools, qCreatedBy(id + "stringHole", EntityType.BODY));
            if (definition.bore > 0 * meter)
            {
                fCylinder(context, id + "drumBore", { "bottomCenter" : origin - n * 1 * millimeter, "topCenter" : top + n * (definition.drumLength + 1 * millimeter), "radius" : definition.bore / 2 });
                tools = append(tools, qCreatedBy(id + "drumBore", EntityType.BODY));
            }
            opBoolean(context, id + "drumCuts", { "tools" : qUnion(tools), "targets" : body, "operationType" : BooleanOperationType.SUBTRACTION });
        }
        const label = (definition.role == GearRole.WHEEL ? "Wheel " : "Pinion ") ~ definition.teeth ~ "T m" ~ roundToPrecision(definition.module / millimeter, 3);
        setProperty(context, { "entities" : body, "propertyType" : PropertyType.NAME, "value" : label });
        opMateConnector(context, id + "axis", { "coordSystem" : coordSystem(origin, frame.xAxis, frame.normal), "owner" : body });
        setFeatureComputedParameter(context, id, { "name" : "roleName", "value" : definition.role == GearRole.WHEEL ? "Wheel" : "Pinion" });
        setFeatureComputedParameter(context, id, { "name" : "moduleText", "value" : roundToPrecision(definition.module / millimeter, 3) });
        reportFeatureInfo(context, id, label ~ ": pitch dia " ~ mm3(2 * g.info.pitchRadius) ~ ", outside dia " ~ mm3(2 * g.info.tipRadius) ~
                ", root dia " ~ mm3(2 * g.info.rootRadius) ~ ", center distance to mate " ~ mm3((definition.teeth + definition.mateTeeth) * definition.module / 2) ~
                ", edge chamfer " ~ mm3(g.chamfer) ~ lightText(removed));
    }, {
            "role" : GearRole.WHEEL, "teeth" : 60, "mateTeeth" : 8, "module" : 1 * millimeter, "addendumPct" : 85,
            "pinionTip" : PinionTip.ROUND, "backlash" : 0.4 * millimeter, "flatRoot" : false, "tipClearance" : 0.35 * millimeter,
            "tipRadius" : 0 * millimeter, "rootRadius" : 0 * millimeter, "center" : qNothing(), "thickness" : 5 * millimeter,
            "flip" : false, "symmetric" : false, "bore" : 0 * millimeter, "clocking" : 0 * degree,
            "edgeChamfer" : false, "chamferSize" : 0.4 * millimeter,
            "drum" : false, "drumDiameter" : 12 * millimeter, "drumLength" : 8 * millimeter,
            "lightweight" : false, "lightening" : 60, "spokes" : 5, "spokeWidth" : 2.4 * millimeter, "rimWidth" : 2.5 * millimeter, "windowRadius" : 2 * millimeter
        });

// ===================== feature: wheel + pinion on one arbor =====================

annotation { "Feature Type Name" : "Clock arbor",
             "Feature Name Template" : "Arbor - wheel #wheelTeeth / pinion #pinionLeaves",
             "Feature Type Description" : "A clock arbor as one part: a cycloidal wheel and its own pinion on a common axis, with an optional hub, a strengthening cone at the joint and a bore through." }
export const clockArbor = defineFeature(function(context is Context, id is Id, definition is map)
    precondition
    {
        annotation { "Group Name" : "Wheel", "Collapsed By Default" : false }
        {
            annotation { "Name" : "Wheel teeth" }
            isInteger(definition.wheelTeeth, TEETH_BOUNDS);
            annotation { "Name" : "Leaves on the pinion it drives" }
            isInteger(definition.wheelMate, LEAF_BOUNDS);
            annotation { "Name" : "Wheel module" }
            isLength(definition.wheelModule, MODULE_BOUNDS);
            annotation { "Name" : "Wheel thickness" }
            isLength(definition.wheelThickness, DEPTH_BOUNDS);
            annotation { "Name" : "Addendum (% of the full pointed tooth)" }
            isReal(definition.addendumPct, PCT_BOUNDS);
            annotation { "Name" : "Backlash (taken from the wheel teeth; pinion leaves stay standard)" }
            isLength(definition.backlash, BACKLASH_BOUNDS);
        }
        annotation { "Group Name" : "Pinion", "Collapsed By Default" : false }
        {
            annotation { "Name" : "Pinion leaves" }
            isInteger(definition.pinionLeaves, LEAF_BOUNDS);
            annotation { "Name" : "Teeth on the wheel that drives it" }
            isInteger(definition.pinionMate, TEETH_BOUNDS);
            annotation { "Name" : "Pinion module" }
            isLength(definition.pinionModule, MODULE_BOUNDS);
            annotation { "Name" : "Pinion length" }
            isLength(definition.pinionLength, PINION_LENGTH_BOUNDS);
            annotation { "Name" : "Leaf tip" }
            definition.pinionTip is PinionTip;
            annotation { "Name" : "Pinion clocking (relative to the wheel)" }
            isAngle(definition.pinionClocking, ANGLE_360_ZERO_DEFAULT_BOUNDS);
        }
        annotation { "Group Name" : "Arbor", "Collapsed By Default" : false }
        {
            annotation { "Name" : "Center (sketch point or mate connector)", "Filter" : EntityType.VERTEX || BodyType.MATE_CONNECTOR, "MaxNumberOfPicks" : 1 }
            definition.center is Query;
            annotation { "Name" : "Opposite direction", "UIHint" : UIHint.OPPOSITE_DIRECTION }
            definition.flip is boolean;
            annotation { "Name" : "Axial offset (moves the wheel's start face along the axis)" }
            isLength(definition.axialOffset, { (millimeter) : [-1000, 0, 1000] } as LengthBoundSpec);
            annotation { "Name" : "Hub length between wheel and pinion (0 = none)" }
            isLength(definition.hubLength, ZERO_BOUNDS);
            annotation { "Name" : "Hub diameter (0 = pinion root diameter)" }
            isLength(definition.hubDiameter, ZERO_BOUNDS);
            annotation { "Name" : "Bore diameter (0 = none)" }
            isLength(definition.bore, ZERO_BOUNDS);
            annotation { "Name" : "Cone at the joint (strengthens the pinion where it meets the wheel)", "Default" : true }
            definition.cone is boolean;
            if (definition.cone)
            {
                annotation { "Name" : "Cone height" }
                isLength(definition.coneHeight, { (millimeter) : [0.1, 3, 100] } as LengthBoundSpec);
            }
        }
        allowancesPrecondition(definition);
        chamferPrecondition(definition);
        lighteningPrecondition(definition);
    }
    {
        const frame = gearFrame(context, definition.center, definition.flip);
        const n = frame.normal;
        const o = frame.origin + n * definition.axialOffset;
        const wheelSpec = { "role" : GearRole.WHEEL, "teeth" : definition.wheelTeeth, "mateTeeth" : definition.wheelMate,
                "module" : definition.wheelModule, "addendumPct" : definition.addendumPct, "pinionTip" : PinionTip.ROUND, "clocking" : 0 * degree };
        const pinionSpec = { "role" : GearRole.PINION, "teeth" : definition.pinionLeaves, "mateTeeth" : definition.pinionMate,
                "module" : definition.pinionModule, "addendumPct" : 85, "pinionTip" : definition.pinionTip, "clocking" : definition.pinionClocking };
        // wheel: chamfer both faces; pinion: only its free end (the end joining the wheel / hub stays sharp)
        const w = makeGear(context, id + "wheel", wheelSpec, definition, o, n, frame.xAxis, definition.wheelThickness, 0 * meter, true, true);
        const pStart = o + n * (definition.wheelThickness + definition.hubLength);
        const p = makeGear(context, id + "pinion", pinionSpec, definition, pStart, n, frame.xAxis, definition.pinionLength, 0 * meter, false, true);
        // lightweight: keep a hub that covers the bore, the pinion, the cone and any hub
        var hubR = max(definition.bore / 2 + 2.4 * millimeter, max(4 * millimeter, p.info.tipRadius + 1 * millimeter));
        if (definition.cone)
            hubR = max(hubR, min(p.info.tipRadius + definition.coneHeight, w.info.rootRadius - 0.5 * millimeter) + 0.5 * millimeter);
        if (definition.hubLength > 0 * meter && definition.hubDiameter > 0 * meter)
            hubR = max(hubR, definition.hubDiameter / 2 + 0.5 * millimeter);
        const removed = lightenWheel(context, id + "lighten", w.body, o, n, frame.xAxis, definition.wheelThickness,
                w.info.rootRadius, definition.wheelModule, hubR, definition);
        var tools = [w.body, p.body];
        if (definition.hubLength > 0 * meter)
        {
            var hubR = definition.hubDiameter > 0 * meter ? definition.hubDiameter / 2 : p.info.rootRadius;
            fCylinder(context, id + "hub", { "bottomCenter" : o + n * (definition.wheelThickness - 0.01 * millimeter),
                        "topCenter" : pStart + n * 0.01 * millimeter, "radius" : hubR });
            tools = append(tools, qCreatedBy(id + "hub", EntityType.BODY));
        }
        if (definition.cone)
        {
            // cone from the wheel face up the pinion: top = pinion root (or hub), base = pinion outside radius + height (~45 deg),
            // kept inside the wheel's tooth roots and no taller than the hub + pinion
            const h = min(definition.coneHeight, definition.hubLength + definition.pinionLength);
            const topR = definition.hubLength > 0 * meter && definition.hubDiameter > 0 * meter ? definition.hubDiameter / 2 : p.info.rootRadius;
            const baseR = min(p.info.tipRadius + definition.coneHeight, w.info.rootRadius - 0.5 * millimeter);
            if (baseR > topR)
            {
                fCone(context, id + "cone", { "bottomCenter" : o + n * (definition.wheelThickness - 0.01 * millimeter),
                            "topCenter" : o + n * (definition.wheelThickness + h), "bottomRadius" : baseR, "topRadius" : topR });
                tools = append(tools, qCreatedBy(id + "cone", EntityType.BODY));
            }
        }
        opBoolean(context, id + "join", { "tools" : qUnion(tools), "operationType" : BooleanOperationType.UNION });
        const body = qUnion([w.body, qCreatedBy(id + "join", EntityType.BODY)]);
        const total = definition.wheelThickness + definition.hubLength + definition.pinionLength;
        if (definition.bore > 0 * meter)
        {
            if (definition.bore / 2 >= min(w.info.rootRadius, p.info.rootRadius))
                throw regenError("Bore is larger than the pinion root circle", ["bore"]);
            fCylinder(context, id + "boreTool", { "bottomCenter" : o - n * 1 * millimeter, "topCenter" : o + n * (total + 1 * millimeter), "radius" : definition.bore / 2 });
            opBoolean(context, id + "boreCut", { "tools" : qCreatedBy(id + "boreTool", EntityType.BODY), "targets" : w.body, "operationType" : BooleanOperationType.SUBTRACTION });
        }
        const label = "Arbor W" ~ definition.wheelTeeth ~ " m" ~ roundToPrecision(definition.wheelModule / millimeter, 3) ~ " / P" ~ definition.pinionLeaves ~ " m" ~ roundToPrecision(definition.pinionModule / millimeter, 3);
        setProperty(context, { "entities" : w.body, "propertyType" : PropertyType.NAME, "value" : label });
        opMateConnector(context, id + "axis", { "coordSystem" : coordSystem(o, frame.xAxis, n), "owner" : w.body });
        reportFeatureInfo(context, id, label ~ ": length " ~ mm3(total) ~ "; wheel outside dia " ~ mm3(2 * w.info.tipRadius) ~ ", chamfer " ~ mm3(w.chamfer) ~
                "; pinion outside dia " ~ mm3(2 * p.info.tipRadius) ~ ", root dia " ~ mm3(2 * p.info.rootRadius) ~ ", chamfer " ~ mm3(p.chamfer) ~ lightText(removed));
    }, {
            "wheelTeeth" : 64, "wheelMate" : 8, "wheelModule" : 1 * millimeter, "wheelThickness" : 5 * millimeter, "addendumPct" : 85,
            "pinionLeaves" : 8, "pinionMate" : 80, "pinionModule" : 1 * millimeter, "pinionLength" : 20 * millimeter,
            "pinionTip" : PinionTip.ROUND, "pinionClocking" : 0 * degree, "center" : qNothing(), "flip" : false,
            "axialOffset" : 0 * millimeter, "hubLength" : 0 * millimeter, "hubDiameter" : 0 * millimeter, "bore" : 3.4 * millimeter, "cone" : true, "coneHeight" : 3 * millimeter,
            "backlash" : 0.4 * millimeter, "flatRoot" : false, "tipClearance" : 0.35 * millimeter, "tipRadius" : 0 * millimeter, "rootRadius" : 0 * millimeter,
            "edgeChamfer" : false, "chamferSize" : 0.4 * millimeter,
            "lightweight" : false, "lightening" : 60, "spokes" : 5, "spokeWidth" : 2.4 * millimeter, "rimWidth" : 2.5 * millimeter, "windowRadius" : 2 * millimeter
        });


// ===================== feature: test plate =====================
// An upright plate on a foot for finding how little weight turns a gear pair. One hole for the wheel's pin,
// and a fan of pinion holes around it, each at a different center distance (nominal + offset), offsets engraved.
// Mate connectors sit in front of every hole (gearGap off the plate) so gears can be placed on them.

annotation { "Feature Type Name" : "Gear test plate",
             "Feature Name Template" : "Test plate m#moduleText #wheelTeeth/#pinionLeaves",
             "Feature Type Description" : "Upright test plate with pinion holes at several center distances around a wheel hole, offsets engraved." }
export const gearTestPlate = defineFeature(function(context is Context, id is Id, definition is map)
    precondition
    {
        annotation { "Name" : "Module" }
        isLength(definition.module, MODULE_BOUNDS);
        annotation { "Name" : "Wheel teeth" }
        isInteger(definition.wheelTeeth, TEETH_BOUNDS);
        annotation { "Name" : "Pinion leaves" }
        isInteger(definition.pinionLeaves, LEAF_BOUNDS);
        annotation { "Group Name" : "Center-distance holes", "Collapsed By Default" : false }
        {
            annotation { "Name" : "First offset from nominal" }
            isLength(definition.firstOffset, { (millimeter) : [-10, -0.2, 10] } as LengthBoundSpec);
            annotation { "Name" : "Offset step" }
            isLength(definition.offsetStep, { (millimeter) : [0.01, 0.1, 5] } as LengthBoundSpec);
            annotation { "Name" : "Number of pinion holes" }
            isInteger(definition.holeCount, { (unitless) : [1, 7, 30] } as IntegerBoundSpec);
            annotation { "Name" : "Hole spacing (along the arc)" }
            isLength(definition.holeSpacing, { (millimeter) : [4, 10, 50] } as LengthBoundSpec);
            annotation { "Name" : "Engrave offsets", "Default" : true }
            definition.labels is boolean;
        }
        annotation { "Group Name" : "Plate", "Collapsed By Default" : false }
        {
            annotation { "Name" : "Pin hole diameter" }
            isLength(definition.pinHole, { (millimeter) : [0.5, 3, 30] } as LengthBoundSpec);
            annotation { "Name" : "Plate thickness" }
            isLength(definition.plateThickness, { (millimeter) : [1, 5, 50] } as LengthBoundSpec);
            annotation { "Name" : "Drop room below the wheel" }
            isLength(definition.dropRoom, { (millimeter) : [0, 60, 1000] } as LengthBoundSpec);
            annotation { "Name" : "Gap between plate and gears" }
            isLength(definition.gearGap, { (millimeter) : [0, 0.5, 20] } as LengthBoundSpec);
            annotation { "Name" : "Foot depth in front" }
            isLength(definition.footFront, { (millimeter) : [0, 40, 500] } as LengthBoundSpec);
        }
    }
    {
        const m = definition.module;
        const cd = (definition.wheelTeeth + definition.pinionLeaves) * m / 2;
        const wheelTipR = definition.wheelTeeth * m / 2 + m;   // a little over the real tip radius
        const t = definition.plateThickness;
        const hc = wheelTipR + definition.dropRoom;
        const W = vector(0 * meter, hc);                         // sketch coords: x = world X, y = world Z
        const n = definition.holeCount;
        const dth = definition.holeSpacing / cd * radian;
        if (n * dth > 300 * degree)
            throw regenError("Too many holes for this center distance - reduce the count or the spacing", ["holeCount"]);
        const sk = newSketchOnPlane(context, id + "plateSketch", { "sketchPlane" : plane(vector(0, 0, 0) * meter, vector(0, -1, 0), vector(1, 0, 0)) });
        var lo = W - vector(10, 10) * millimeter;
        var hi = W + vector(10, 10) * millimeter;
        skCircle(sk, "wheelHole", { "center" : W, "radius" : definition.pinHole / 2 });
        var holes = [];
        for (var i = 0; i < n; i += 1)
        {
            const th = (i - (n - 1) / 2) * dth;
            const off = definition.firstOffset + i * definition.offsetStep;
            const dir = vector(cos(th), sin(th));
            const p = W + dir * (cd + off);
            holes = append(holes, { "p" : p, "off" : off, "dir" : dir });
            skCircle(sk, "pinHole" ~ i, { "center" : p, "radius" : definition.pinHole / 2 });
            const q = W + dir * (cd + off + (definition.labels ? 9 : 0) * millimeter);
            for (var c in [p, q])
            {
                lo = vector(min(lo[0], c[0] - 8 * millimeter), min(lo[1], c[1] - 8 * millimeter));
                hi = vector(max(hi[0], c[0] + 8 * millimeter), max(hi[1], c[1] + 8 * millimeter));
            }
        }
        lo = vector(lo[0], 0 * meter);
        skRectangle(sk, "outline", { "firstCorner" : lo, "secondCorner" : hi });
        skSolve(sk);
        opExtrude(context, id + "plate", { "entities" : qSketchRegion(id + "plateSketch", true), "direction" : vector(0, 1, 0),
                    "endBound" : BoundingType.BLIND, "endDepth" : t });
        var plateBody = qCreatedBy(id + "plate", EntityType.BODY);
        fCuboid(context, id + "foot", { "corner1" : vector(lo[0], -definition.footFront, 0 * meter), "corner2" : vector(hi[0], t + 15 * millimeter, t) });
        opBoolean(context, id + "footJoin", { "tools" : qUnion([plateBody, qCreatedBy(id + "foot", EntityType.BODY)]), "operationType" : BooleanOperationType.UNION });
        plateBody = qUnion([plateBody, qCreatedBy(id + "footJoin", EntityType.BODY)]);

        if (definition.labels)
        {
            const lsk = newSketchOnPlane(context, id + "labelSketch", { "sketchPlane" : plane(vector(0, 0, 0) * meter, vector(0, -1, 0), vector(1, 0, 0)) });
            for (var i = 0; i < n; i += 1)
            {
                const h = holes[i];
                const v = roundToPrecision(h.off / millimeter, 2);
                const txt = (v > 0 ? "+" : "") ~ v;
                const q = W + h.dir * (cd + h.off + 6.5 * millimeter);
                skText(lsk, "label" ~ i, { "text" : txt, "fontName" : "OpenSans-Bold.ttf",
                            "firstCorner" : q - vector(3.5, 1.6) * millimeter, "secondCorner" : q + vector(3.5, 1.6) * millimeter });
            }
            const title = "m" ~ roundToPrecision(m / millimeter, 3) ~ " " ~ definition.wheelTeeth ~ "/" ~ definition.pinionLeaves;
            skText(lsk, "title", { "text" : title, "fontName" : "OpenSans-Bold.ttf",
                        "firstCorner" : vector(lo[0] + 3 * millimeter, 4 * millimeter + t), "secondCorner" : vector(lo[0] + 33 * millimeter, 10 * millimeter + t) });
            skSolve(lsk);
            opExtrude(context, id + "engrave", { "entities" : qSketchRegion(id + "labelSketch", true), "direction" : vector(0, 1, 0),
                        "endBound" : BoundingType.BLIND, "endDepth" : 0.6 * millimeter });
            opBoolean(context, id + "engraveCut", { "tools" : qCreatedBy(id + "engrave", EntityType.BODY), "targets" : plateBody, "operationType" : BooleanOperationType.SUBTRACTION });
        }
        setProperty(context, { "entities" : plateBody, "propertyType" : PropertyType.NAME, "value" : "Test plate m" ~ roundToPrecision(m / millimeter, 3) ~ " " ~ definition.wheelTeeth ~ "-" ~ definition.pinionLeaves });

        // mate connectors in front of the holes; gear axis points out of the plate (-Y)
        const front = vector(0, -1, 0);
        opMateConnector(context, id + "wheelSeat", { "coordSystem" : coordSystem(vector(W[0], -definition.gearGap, W[1]), vector(1, 0, 0), front), "owner" : plateBody });
        for (var i = 0; i < n; i += 1)
        {
            const p = holes[i].p;
            opMateConnector(context, id + ("pinionSeat" ~ i), { "coordSystem" : coordSystem(vector(p[0], -definition.gearGap, p[1]), vector(1, 0, 0), front), "owner" : plateBody });
        }
        opDeleteBodies(context, id + "cleanup", { "entities" : qUnion([qCreatedBy(id + "plateSketch", EntityType.BODY), qCreatedBy(id + "labelSketch", EntityType.BODY)]) });
        setFeatureComputedParameter(context, id, { "name" : "moduleText", "value" : roundToPrecision(m / millimeter, 3) });
        reportFeatureInfo(context, id, "Nominal center distance " ~ mm3(cd) ~ "; pinion holes from " ~ mm3(cd + definition.firstOffset) ~ " to " ~
                mm3(cd + definition.firstOffset + (n - 1) * definition.offsetStep) ~ "; wheel center " ~ mm3(hc) ~ " above the table");
    }, {
            "module" : 1 * millimeter, "wheelTeeth" : 60, "pinionLeaves" : 8, "firstOffset" : -0.2 * millimeter, "offsetStep" : 0.1 * millimeter,
            "holeCount" : 7, "holeSpacing" : 10 * millimeter, "labels" : true, "pinHole" : 3 * millimeter, "plateThickness" : 5 * millimeter,
            "dropRoom" : 60 * millimeter, "gearGap" : 0.5 * millimeter, "footFront" : 40 * millimeter
        });

// ===================== shared parts of the dialogs =====================

export predicate allowancesPrecondition(definition is map)
{
    annotation { "Group Name" : "Print allowances", "Collapsed By Default" : false }
    {
        annotation { "Name" : "Tip clearance (extra root depth)" }
        isLength(definition.tipClearance, CLEAR_BOUNDS);
        annotation { "Name" : "Tip rounding radius" }
        isLength(definition.tipRadius, ZERO_BOUNDS);
        annotation { "Name" : "Flat root (instead of full round)" }
        definition.flatRoot is boolean;
        if (definition.flatRoot)
        {
            annotation { "Name" : "Root fillet radius" }
            isLength(definition.rootRadius, ZERO_BOUNDS);
        }
    }
}

export predicate chamferPrecondition(definition is map)
{
    annotation { "Group Name" : "Edge chamfer", "Collapsed By Default" : false }
    {
        annotation { "Name" : "Chamfer the outline edges (slow on big wheels; slicer elephant-foot compensation does the same job)", "Default" : false }
        definition.edgeChamfer is boolean;
        if (definition.edgeChamfer)
        {
            annotation { "Name" : "Chamfer size" }
            isLength(definition.chamferSize, CHAMFER_BOUNDS);
        }
    }
}

// ===================== building one gear =====================

function mm3(v is ValueWithUnits) returns string
{
    return roundToPrecision(v / millimeter, 3) ~ " mm";
}

export predicate lighteningPrecondition(definition is map)
{
    annotation { "Group Name" : "Lightweight", "Collapsed By Default" : false }
    {
        annotation { "Name" : "Lightweight (cut windows between spokes)", "Default" : false }
        definition.lightweight is boolean;
        if (definition.lightweight)
        {
            annotation { "Name" : "Amount (% of the removable web)" }
            isReal(definition.lightening, LW_PCT_BOUNDS);
            annotation { "Name" : "Spokes" }
            isInteger(definition.spokes, LW_SPOKE_BOUNDS);
            annotation { "Name" : "Minimum spoke width" }
            isLength(definition.spokeWidth, LW_SPOKEW_BOUNDS);
            annotation { "Name" : "Minimum rim (below the tooth roots)" }
            isLength(definition.rimWidth, LW_RIM_BOUNDS);
            annotation { "Name" : "Window corner radius" }
            isLength(definition.windowRadius, LW_CORNER_BOUNDS);
        }
    }
}

// ===================== lightweight ("crossing out") =====================
// Cuts windows between straight, parallel-sided spokes, leaving a rim under the teeth and a hub at the centre.
// 100 % = the biggest windows that keep the minimum spoke width, rim and hub; lower values shrink every window
// edge inward by the same amount (spokes get wider, rim and hub thicker), so 0 % = solid.
// Spokes instead of round holes: they keep material at the rim, where it stiffens the wheel most per gram,
// and parallel sides print as whole extrusion lines (2.4 mm = 6 lines of a 0.4 mm nozzle).
// Returns the fraction of the wheel's volume removed.
function lightenWheel(context is Context, id is Id, wheel is Query, origin is Vector, normal is Vector, xAxis is Vector,
    thickness is ValueWithUnits, rootR is ValueWithUnits, module is ValueWithUnits, hubR is ValueWithUnits, definition is map) returns number
{
    if (definition.lightweight != true || definition.lightening == undefined || definition.lightening <= 0)
        return 0;
    const L = min(definition.lightening, 100) / 100;
    const n = definition.spokes;
    const pitch = 2 * PI / n;                                            // radians
    const Rr = rootR - max(definition.rimWidth, 1.25 * module);          // inside of the rim
    const Rh = hubR;
    const w = definition.spokeWidth;
    if (Rr - Rh < 1.5 * millimeter)
        return 0;
    const widthMid = (Rr + Rh) / 2 * pitch - w;
    if (widthMid < 1.5 * millimeter)
        return 0;
    const delta = (1 - L) * 0.5 * min(Rr - Rh, widthMid) * 0.95;         // inset of every window edge
    const hw = w / 2 + delta;
    const r1 = Rr - delta;
    var r0 = Rh + delta;
    r0 = max(r0, hw / sin((pitch - 0.06) / 2 * radian));               // keep a gap between spokes at the hub
    if (r1 - r0 < 0.8 * millimeter)
        return 0;
    const before = evVolume(context, { "entities" : wheel });
    const pl = plane(origin - normal * 0.5 * millimeter, normal, xAxis);
    const sk = newSketchOnPlane(context, id + "sketch", { "sketchPlane" : pl });
    var minChord = 1e9 * millimeter;
    for (var i = 0; i < n; i += 1)
    {
        const a0 = i * pitch;
        const a1 = (i + 1) * pitch;
        const s0 = a0 + asin(hw / r0) / radian;
        const s1 = a0 + asin(hw / r1) / radian;
        const e0 = a1 - asin(hw / r0) / radian;
        const e1 = a1 - asin(hw / r1) / radian;
        minChord = min(minChord, r0 * (e0 - s0));
        const tag = "w" ~ i;
        skLineSegment(sk, tag ~ "a", { "start" : polarPt(r0, s0), "end" : polarPt(r1, s1) });
        skArc(sk, tag ~ "b", { "start" : polarPt(r1, s1), "mid" : polarPt(r1, (s1 + e1) / 2), "end" : polarPt(r1, e1) });
        skLineSegment(sk, tag ~ "c", { "start" : polarPt(r1, e1), "end" : polarPt(r0, e0) });
        skArc(sk, tag ~ "d", { "start" : polarPt(r0, e0), "mid" : polarPt(r0, (s0 + e0) / 2), "end" : polarPt(r0, s0) });
    }
    skSolve(sk);
    opExtrude(context, id + "tools", { "entities" : qSketchRegion(id + "sketch"), "direction" : normal,
                "endBound" : BoundingType.BLIND, "endDepth" : thickness + 1 * millimeter });
    const rf = min(definition.windowRadius, min(0.45 * (r1 - r0), 0.45 * minChord));
    if (rf > 0.05 * millimeter)
    {
        try silent
        {
            opFillet(context, id + "round", { "entities" : qParallelEdges(qCreatedBy(id + "tools", EntityType.EDGE), normal), "radius" : rf });
        }
    }
    opBoolean(context, id + "cut", { "tools" : qCreatedBy(id + "tools", EntityType.BODY), "targets" : wheel,
                "operationType" : BooleanOperationType.SUBTRACTION });
    opDeleteBodies(context, id + "deleteSketch", { "entities" : qCreatedBy(id + "sketch", EntityType.BODY) });
    const after = evVolume(context, { "entities" : wheel });
    return (before - after) / before;
}

function polarPt(r is ValueWithUnits, a is number) returns Vector
{
    return vector(r * cos(a * radian), r * sin(a * radian));
}

function lightText(removed is number) returns string
{
    return removed > 0 ? "; lightweight: " ~ roundToPrecision(removed * 100, 0) ~ "% of the wheel removed" : "";
}

function gearFrame(context is Context, center is Query, flip is boolean) returns map
{
    var origin = vector(0, 0, 0) * meter;
    var xAxis = vector(1, 0, 0);
    var normal = vector(0, 0, 1);
    if (size(evaluateQuery(context, center)) > 0)
    {
        const mc = evaluateQuery(context, qBodyType(center, BodyType.MATE_CONNECTOR));
        if (size(mc) > 0)
        {
            const cs = evMateConnector(context, { "mateConnector" : mc[0] });
            origin = cs.origin;
            xAxis = cs.xAxis;
            normal = cs.zAxis;
        }
        else
        {
            origin = evVertexPoint(context, { "vertex" : center });
            try silent
            {
                const sp = evOwnerSketchPlane(context, { "entity" : center });
                normal = sp.normal;
                xAxis = sp.x;
            }
        }
    }
    if (flip)
        normal = -normal;
    return { "origin" : origin, "xAxis" : xAxis, "normal" : normal };
}

// Builds one gear body from `origin` along `normal`. chamferStart / chamferEnd say which end faces get the edge chamfer.
function makeGear(context is Context, id is Id, spec is map, definition is map, origin is Vector, normal is Vector, xAxis is Vector,
    thickness is ValueWithUnits, bore is ValueWithUnits, chamferStart is boolean, chamferEnd is boolean) returns map
{
    const m = spec.module;
    const R = spec.teeth * m / 2;
    const skPlane = plane(origin, normal, xAxis);
    const sk = newSketchOnPlane(context, id + "profile", { "sketchPlane" : skPlane });
    var info;
    if (spec.role == GearRole.WHEEL)
        info = drawWheel(sk, spec.teeth, spec.mateTeeth, m, spec.addendumPct / 100, definition.backlash, definition.tipClearance, spec.clocking, !definition.flatRoot);
    else
        info = drawPinion(sk, spec.teeth, spec.mateTeeth, m, spec.pinionTip, 0 * meter, definition.tipClearance, spec.clocking, !definition.flatRoot);
    info.pitchRadius = R;
    if (bore > 0 * meter)
    {
        if (bore / 2 >= info.rootRadius)
            throw regenError("Bore is larger than the root circle", ["bore"]);
        skCircle(sk, "bore", { "center" : vector(0, 0) * meter, "radius" : bore / 2 });
    }
    skSolve(sk);
    opExtrude(context, id + "body", {
                "entities" : qSketchRegion(id + "profile", true),
                "direction" : normal,
                "endBound" : BoundingType.BLIND,
                "endDepth" : thickness });
    const body = qCreatedBy(id + "body", EntityType.BODY);

    // rounding of tips and roots (edges parallel to the axis)
    var tipEdges = [];
    var rootEdges = [];
    const wantTips = definition.tipRadius > 0 * meter;
    const wantRoots = definition.flatRoot && definition.rootRadius > 0 * meter;
    // checking every edge is slow, so only do it when a rounding is actually asked for
    for (var e in (wantTips || wantRoots) ? evaluateQuery(context, qParallelEdges(qOwnedByBody(body, EntityType.EDGE), normal)) : [])
    {
        const p = evEdgeTangentLine(context, { "edge" : e, "parameter" : 0.5 }).origin;
        const v = p - origin;
        const r = norm(v - dot(v, normal) * normal);
        if (r > R + 0.05 * m)
            tipEdges = append(tipEdges, e);
        else if (r < R - 0.05 * m && r > info.rootRadius - 0.01 * m && evEdgeConvexity(context, { "edge" : e }) == EdgeConvexityType.CONCAVE)
            rootEdges = append(rootEdges, e);
    }
    if (definition.tipRadius > 0 * meter && size(tipEdges) > 0)
        opFillet(context, id + "tipRound", { "entities" : qUnion(tipEdges), "radius" : definition.tipRadius });
    if (definition.flatRoot && definition.rootRadius > 0 * meter && size(rootEdges) > 0)
        opFillet(context, id + "rootRound", { "entities" : qUnion(rootEdges), "radius" : definition.rootRadius });

    // edge chamfer around the outline of the chosen end faces.
    var sizes = [];
    // one fixed size, picked by the user (no more searching for the largest that fits: it was slow)
    if (definition.edgeChamfer != false && definition.chamferSize > 0 * meter)
        sizes = [definition.chamferSize];
    var used = 0 * meter;
    var faces = [];
    if (chamferStart)
        faces = append(faces, qCoincidesWithPlane(qOwnedByBody(body, EntityType.FACE), plane(origin, normal)));
    if (chamferEnd)
        faces = append(faces, qCoincidesWithPlane(qOwnedByBody(body, EntityType.FACE), plane(origin + normal * thickness, normal)));
    if (size(sizes) > 0 && size(faces) > 0)
    {
        const edges = qAdjacent(qUnion(faces), AdjacencyType.EDGE, EntityType.EDGE);
        if (size(evaluateQuery(context, edges)) > 0)
        {
            for (var k = 0; k < size(sizes); k += 1)
            {
                var ok = false;
                try silent
                {
                    opChamfer(context, id + ("edgeChamfer" ~ k), { "entities" : edges, "chamferType" : ChamferType.EQUAL_OFFSETS,
                                "width" : sizes[k], "tangentPropagation" : false });
                    ok = true;
                }
                if (ok)
                {
                    used = sizes[k];
                    break;
                }
            }
            if (used == 0 * meter)
                reportFeatureWarning(context, id, "The edge chamfer didn't fit; try a smaller size");
        }
    }
    opDeleteBodies(context, id + "cleanup", { "entities" : qCreatedBy(id + "profile", EntityType.BODY) });
    return { "body" : body, "info" : info, "chamfer" : used };
}

// ===================== geometry helpers =====================

function pol(r is ValueWithUnits, a is ValueWithUnits) returns Vector
{
    return vector(r * cos(a), r * sin(a));
}

function rot(v is Vector, a is ValueWithUnits) returns Vector
{
    return vector(v[0] * cos(a) - v[1] * sin(a), v[0] * sin(a) + v[1] * cos(a));
}

function angOf(v is Vector) returns ValueWithUnits
{
    return atan2(v[1], v[0]);
}

function len2(v is Vector) returns ValueWithUnits
{
    return sqrt(v[0] * v[0] + v[1] * v[1]);
}

// Epicycloid: circle of radius r rolling outside a circle of radius R, tracing point starts at (R, 0).
// t is the angle (radians, unitless) the rolling circle's center has moved around.
function epi(R is ValueWithUnits, r is ValueWithUnits, t is number) returns Vector
{
    const k = (R + r) / r;
    return vector((R + r) * cos(t * radian) - r * cos(k * t * radian), (R + r) * sin(t * radian) - r * sin(k * t * radian));
}

// Theoretical (pointed) wheel addendum: where the epicycloid flank that starts at half-tooth angle a
// reaches the tooth's centerline.
function pointedTip(R is ValueWithUnits, r is ValueWithUnits, halfAngle is ValueWithUnits) returns map
{
    var lo = 0;
    var hi = 2.0;
    for (var i = 0; i < 80; i += 1)
    {
        const mid = (lo + hi) / 2;
        if (angOf(epi(R, r, mid)) < halfAngle)
            lo = mid;
        else
            hi = mid;
    }
    return { "t" : lo, "radius" : len2(epi(R, r, lo)) };
}

function tAtRadius(R is ValueWithUnits, r is ValueWithUnits, target is ValueWithUnits, tMax is number) returns number
{
    var lo = 0;
    var hi = tMax;
    for (var i = 0; i < 80; i += 1)
    {
        const mid = (lo + hi) / 2;
        if (len2(epi(R, r, mid)) < target)
            lo = mid;
        else
            hi = mid;
    }
    return lo;
}

// Wheel: radial flanks, epicycloidal addendum (rolling circle = half the pinion pitch radius).
function drawWheel(sk is Sketch, z is number, zm is number, m is ValueWithUnits, pct is number,
    backlash is ValueWithUnits, clearance is ValueWithUnits, clocking is ValueWithUnits, fullRoot is boolean) returns map
{
    const R = z * m / 2;
    const r = zm * m / 4;                                 // half of the pinion pitch radius
    const thick = PI * m / 2 - backlash;                  // tooth thickness at the pitch circle
    if (thick <= 0.2 * m)
        throw regenError("Backlash is too large for this module", ["backlash"]);
    const a = thick / (2 * R) * radian;                   // half-tooth angle
    const full = pointedTip(R, r, a);
    const ha = (full.radius - R) * pct;                   // addendum actually used
    const pointed = pct >= 0.999;
    const tEnd = pointed ? full.t : tAtRadius(R, r, R + ha, full.t);
    // deep enough for the mating pinion's tip: BS 978 medium ogive (0.670 m, 0.805 m above 10 leaves), which also
    // covers the round tip (0.525 m / 0.625 m)
    const rootR = R - ((zm <= 10 ? 0.670 : 0.805) * m + clearance);
    if (rootR <= 0 * meter)
        throw regenError("Root circle is not positive - too few teeth for this module");
    const pitch = 2 * PI / z * radian;
    const rs = fullRoot ? min(fullRootStart(rootR, pitch / 2 - a), R) : rootR;
    const n = 10;
    var prevLeftRoot = undefined;
    var firstRightRoot = undefined;
    for (var i = 0; i < z; i += 1)
    {
        const c = i * pitch + clocking;
        // right flank (clockwise side): epicycloid starting at angle c - a, rising toward the centerline
        var right = [];
        var left = [];
        for (var j = 0; j <= n; j += 1)
        {
            const t = tEnd * j / n;
            const p = epi(R, r, t);
            right = append(right, rot(p, c - a));
            left = append(left, rot(vector(p[0], -p[1]), c + a));
        }
        const rootRight = pol(rs, c - a);
        const rootLeft = pol(rs, c + a);
        skLineSegment(sk, "fr" ~ i, { "start" : rootRight, "end" : right[0] });
        skFitSpline(sk, "er" ~ i, { "points" : right });
        if (!pointed)
        {
            skArc(sk, "tip" ~ i, { "start" : right[n], "mid" : pol(R + ha, c), "end" : left[n] });
        }
        var leftRev = [];
        for (var j = n; j >= 0; j -= 1)
            leftRev = append(leftRev, left[j]);
        skFitSpline(sk, "el" ~ i, { "points" : leftRev });
        skLineSegment(sk, "fl" ~ i, { "start" : left[0], "end" : rootLeft });
        if (prevLeftRoot != undefined)
            skArc(sk, "root" ~ i, { "start" : prevLeftRoot, "mid" : pol(rootR, c - pitch / 2), "end" : rootRight });
        else
            firstRightRoot = rootRight;
        prevLeftRoot = rootLeft;
    }
    skArc(sk, "root0", { "start" : prevLeftRoot, "mid" : pol(rootR, clocking - pitch / 2), "end" : firstRightRoot });
    var land = 0 * meter;
    if (!pointed)
    {
        const p = epi(R, r, tEnd);
        land = 2 * len2(p) * abs(sin(a - angOf(p)));
    }
    return { "rootRadius" : rootR, "tipRadius" : R + ha, "tipLand" : land };
}

// Pinion: radial flanks, semicircular or BS 978 ogival tips. Root is deep enough for the mating wheel's
// full pointed addendum plus the tip clearance.
function drawPinion(sk is Sketch, z is number, zm is number, m is ValueWithUnits, tip is PinionTip,
    backlash is ValueWithUnits, clearance is ValueWithUnits, clocking is ValueWithUnits, fullRoot is boolean) returns map
{
    const R = z * m / 2;
    const leafFactor = z <= 10 ? 1.05 : 1.25;
    const w = leafFactor * m - backlash;                  // leaf width at the pitch circle
    if (w <= 0.3 * m)
        throw regenError("Backlash is too large for this module", ["backlash"]);
    const a = w / (2 * R) * radian;
    // mating wheel's full pointed addendum
    const Rw = zm * m / 2;
    const wheelHalf = (PI * m / 2) / (2 * Rw) * radian;
    const wheelTip = pointedTip(Rw, R / 2, wheelHalf);
    const rootR = R - ((wheelTip.radius - Rw) + clearance);
    if (rootR <= 0 * meter)
        throw regenError("Root circle is not positive - too few leaves for this module");
    var ha;
    var rho;
    if (tip == PinionTip.ROUND)
    {
        ha = w / 2;
        rho = w / 2;
    }
    else
    {
        const fa = z <= 7 ? 0.855 : (z <= 10 ? 0.670 : 0.805);
        const fr = z <= 7 ? 1.050 : (z <= 10 ? 0.700 : 0.840);
        ha = fa * m;
        rho = fr * m;
    }
    const pitch = 2 * PI / z * radian;
    const rs = fullRoot ? min(fullRootStart(rootR, pitch / 2 - a), R * cos(a)) : rootR;
    var prevLeftRoot = undefined;
    var firstRightRoot = undefined;
    for (var i = 0; i < z; i += 1)
    {
        const c = i * pitch + clocking;
        const rootRight = pol(rs, c - a);
        const rootLeft = pol(rs, c + a);
        const pitchRight = pol(R, c - a);
        const pitchLeft = pol(R, c + a);
        const apex = pol(R + ha, c);
        skLineSegment(sk, "fr" ~ i, { "start" : rootRight, "end" : pitchRight });
        if (tip == PinionTip.ROUND)
        {
            // semicircle on the leaf: centered on the pitch-circle chord midpoint
            skArc(sk, "tip" ~ i, { "start" : pitchRight, "mid" : (pitchRight + pitchLeft) / 2 + w / 2 * vector(cos(c), sin(c)), "end" : pitchLeft });
        }
        else
        {
            skArc(sk, "tipR" ~ i, { "start" : pitchRight, "mid" : ogiveMid(pitchRight, apex, rho, c), "end" : apex });
            skArc(sk, "tipL" ~ i, { "start" : apex, "mid" : ogiveMid(apex, pitchLeft, rho, c), "end" : pitchLeft });
        }
        skLineSegment(sk, "fl" ~ i, { "start" : pitchLeft, "end" : rootLeft });
        if (prevLeftRoot != undefined)
            skArc(sk, "root" ~ i, { "start" : prevLeftRoot, "mid" : pol(rootR, c - pitch / 2), "end" : rootRight });
        else
            firstRightRoot = rootRight;
        prevLeftRoot = rootLeft;
    }
    skArc(sk, "root0", { "start" : prevLeftRoot, "mid" : pol(rootR, clocking - pitch / 2), "end" : firstRightRoot });
    return { "rootRadius" : rootR, "tipRadius" : R + ha, "tipLand" : tip == PinionTip.ROUND ? w : 0 * meter };
}

// Full round root: the circle that touches both radial flanks (half-gap angle phi) and the root circle.
// Returns the radius where it meets the flanks; the root arc through the gap's bottom point is then that circle.
function fullRootStart(rootR is ValueWithUnits, phi is ValueWithUnits) returns ValueWithUnits
{
    const s = sin(phi);
    const rho = rootR * s / (1 - s);
    return (rootR + rho) * cos(phi);
}

// Mid point of a circular arc of radius rho from p to q that bulges outward (away from the gear center).
function ogiveMid(p is Vector, q is Vector, rho is ValueWithUnits, c is ValueWithUnits) returns Vector
{
    const chord = q - p;
    const L = len2(chord);
    const mid = (p + q) / 2;
    const h = sqrt(max(rho * rho - L * L / 4, 0 * meter * meter));
    const nrm = vector(-chord[1] / L, chord[0] / L);
    // the arc's center is on the inner side; the arc bulges toward the outward normal
    var outward = nrm;
    if (dot(outward, vector(cos(c), sin(c))) < 0)
        outward = -outward;
    const center = mid - outward * h;
    return center + outward * rho;
}

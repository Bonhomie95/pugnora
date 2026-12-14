# Bakes every clip to Resources/BoxerClips.json:  Blender -b --factory-startup -P tools/blender/boxer_anim.py
import bpy, math, os, sys, json
JN = ["Root","Hips","Spine","Head","UpperArmL","ForearmL","GloveL","UpperArmR","ForearmR","GloveR","ThighL","ShinL","FootL","ThighR","ShinR","FootR"]
HERE = os.path.dirname(os.path.abspath(__file__))
if "Root" not in bpy.data.objects:          # headless: build the joint rig first
    sys.path.insert(0, HERE); import boxer_model; boxer_model.build("M")
J = {n: bpy.data.objects[n] for n in JN}
FPS = 30

def setpose(pose, loc=None):
    for o in J.values(): o.rotation_mode = 'XYZ'; o.rotation_euler = (0,0,0)
    J["Root"].location = (0,0,0); J["Hips"].location = (0,0,0.95)
    for n,(x,y,z) in pose.items(): J[n].rotation_euler = (math.radians(x),math.radians(y),math.radians(z))
    if loc:
        for n,(x,y,z) in loc.items():
            base = (0,0,0.95) if n == "Hips" else (0,0,0)
            J[n].location = (base[0]+x, base[1]+y, base[2]+z)

# ---- poses (degrees, XYZ euler, parent-local). Forward = -Y. Arm raise forward = negative X rotation.
GUARD = {"Spine":(8,0,-14),"Head":(-4,0,10),
 "UpperArmL":(-40,0,-6),"ForearmL":(-105,0,0),"UpperArmR":(-40,0,14),"ForearmR":(-105,0,0),
 "ThighL":(-16,0,0),"ShinL":(14,0,0),"ThighR":(14,0,0),"ShinR":(20,0,0),"Hips":(0,0,-10)}

def P(**ov):
    d = dict(GUARD); d.update(ov); return d

LOOSE = dict(UpperArmL=(-32,0,-6), ForearmL=(-88,0,0), UpperArmR=(-32,0,14), ForearmR=(-88,0,0))
HIGH = dict(UpperArmL=(-58,0,-14), ForearmL=(-120,0,0), UpperArmR=(-58,0,20), ForearmR=(-120,0,0), Spine=(14,0,-10), Head=(8,0,6))

# key poses used by the clips
JAB_WIND = P(UpperArmL=(-28,0,-4), ForearmL=(-128,0,0), Spine=(8,0,-6))
JAB_HIT = P(UpperArmL=(-88,0,-2), ForearmL=(-8,0,0), Spine=(10,0,-34), Hips=(0,0,-18))
CROSS_WIND = P(UpperArmR=(-30,0,10), ForearmR=(-130,0,0), Spine=(8,0,-24), Hips=(0,0,-22))
CROSS_HIT = P(UpperArmR=(-88,0,12), ForearmR=(-6,0,0), Spine=(12,0,32), Hips=(0,0,18), ThighR=(4,0,0), ShinR=(10,0,0))
HOOKL_WIND = P(UpperArmL=(-15,-80,34), ForearmL=(-95,0,0), Spine=(6,0,12))
HOOKL_HIT = P(UpperArmL=(-15,-80,-34), ForearmL=(-95,0,0), Spine=(10,0,-34), Hips=(0,0,-20))
HOOKR_WIND = P(UpperArmR=(-15,80,-34), ForearmR=(-95,0,0), Spine=(6,0,-30), Hips=(0,0,-22))
HOOKR_HIT = P(UpperArmR=(-15,80,34), ForearmR=(-95,0,0), Spine=(10,0,34), Hips=(0,0,18))
UPPER_WIND = P(UpperArmR=(-8,0,10), ForearmR=(-55,0,0), Spine=(20,0,-18), ThighL=(-20,0,0), ShinL=(34,0,0), ThighR=(18,0,0), ShinR=(40,0,0))
UPPER_HIT = P(UpperArmR=(-58,0,10), ForearmR=(-125,0,0), Spine=(2,0,26), Hips=(0,0,14))
DAZED_A = P(Spine=(14,10,-14), Head=(-12,8,10), ThighL=(-4,0,0), ShinL=(30,0,0), ThighR=(18,0,0), ShinR=(34,0,0), **LOOSE)
DOWN = {"Spine":(-5,0,0),"Head":(-10,0,0),"UpperArmL":(8,0,-55),"ForearmL":(-10,0,0),"UpperArmR":(8,0,55),"ForearmR":(-10,0,0),
        "ThighL":(-10,0,-10),"ShinL":(30,0,0),"ThighR":(-4,0,10),"ShinR":(20,0,0)}
DOWN_LOC = {"Root":(0,-0.4,0.16)}
DOWN_ROOT = {"Root":(-88,0,0)}

def hit_loc(x=0,y=0,z=0): return {"Hips":(x,y,z)}

# name: (frames, loop, [(frame, pose, rootrot, loc)])
def K(f, pose, loc=None, rr=None): return (f, pose, loc or {}, rr or {})
CLIPS = {
 "Idle": (24, True, [K(0,P(**LOOSE)), K(12,P(**dict(LOOSE, Spine=(11,0,-14))), {"Hips":(0,0,-0.03)}), K(24,P(**LOOSE))]),
 "Guard": (24, True, [K(0,P(**HIGH)), K(12,P(**dict(HIGH, Spine=(16,0,-10))), {"Hips":(0,0,-0.03)}), K(24,P(**HIGH))]),
 "Jab": (12, False, [K(0,P(**LOOSE)), K(2,JAB_WIND), K(5,JAB_HIT, hit_loc(0,-0.06,0)), K(8,JAB_HIT, hit_loc(0,-0.05,0)), K(12,P(**LOOSE))]),
 "Cross": (16, False, [K(0,P(**LOOSE)), K(3,CROSS_WIND), K(7,CROSS_HIT, hit_loc(0,-0.1,-0.02)), K(11,CROSS_HIT, hit_loc(0,-0.08,-0.02)), K(16,P(**LOOSE))]),
 "HookL": (16, False, [K(0,P(**LOOSE)), K(3,HOOKL_WIND), K(7,HOOKL_HIT, hit_loc(0,-0.05,-0.03)), K(11,HOOKL_HIT), K(16,P(**LOOSE))]),
 "HookR": (16, False, [K(0,P(**LOOSE)), K(3,HOOKR_WIND), K(7,HOOKR_HIT, hit_loc(0,-0.07,-0.03)), K(11,HOOKR_HIT), K(16,P(**LOOSE))]),
 "Uppercut": (18, False, [K(0,P(**LOOSE)), K(4,UPPER_WIND, hit_loc(0,0,-0.12)), K(8,UPPER_HIT, hit_loc(0,-0.08,0.03)), K(12,UPPER_HIT), K(18,P(**LOOSE))]),
 "SlipL": (10, False, [K(0,P(**HIGH)), K(4,P(**dict(HIGH, Spine=(14,18,-10), Head=(8,-10,6))), hit_loc(0.13,0,-0.06)), K(7,P(**dict(HIGH, Spine=(14,14,-10))), hit_loc(0.1,0,-0.05)), K(10,P(**HIGH))]),
 "SlipR": (10, False, [K(0,P(**HIGH)), K(4,P(**dict(HIGH, Spine=(14,-18,-10), Head=(8,10,6))), hit_loc(-0.13,0,-0.06)), K(7,P(**dict(HIGH, Spine=(14,-14,-10))), hit_loc(-0.1,0,-0.05)), K(10,P(**HIGH))]),
 "Step": (16, True, [K(0,P(**HIGH)), K(4,P(**dict(HIGH, ThighL=(-28,0,0), ShinL=(22,0,0), ThighR=(22,0,0), ShinR=(30,0,0))), hit_loc(0,0,-0.02)), K(8,P(**HIGH)), K(12,P(**dict(HIGH, ThighL=(2,0,0), ShinL=(8,0,0), ThighR=(-6,0,0), ShinR=(10,0,0))), hit_loc(0,0,-0.02)), K(16,P(**HIGH))]),
 "HitHead": (14, False, [K(0,P(**HIGH)), K(3,P(**dict(HIGH, Head=(-34,0,16), Spine=(-6,0,-14))), hit_loc(0,0.09,-0.02)), K(7,P(**dict(HIGH, Head=(-16,0,12), Spine=(6,0,-14))), hit_loc(0,0.05,0)), K(14,P(**HIGH))]),
 "GuardHit": (8, False, [K(0,P(**HIGH)), K(2,P(**dict(HIGH, Spine=(8,0,-10), Head=(2,0,6), UpperArmL=(-66,0,-16), UpperArmR=(-66,0,22))), hit_loc(0,0.05,-0.03)), K(8,P(**HIGH))]),
 "HitBody": (14, False, [K(0,P(**HIGH)), K(3,P(**dict(HIGH, Spine=(30,0,-14), Head=(14,0,10))), hit_loc(0,0.06,-0.05)), K(8,P(**dict(HIGH, Spine=(22,0,-14))), hit_loc(0,0.03,-0.03)), K(14,P(**HIGH))]),
 "Dazed": (32, True, [K(0,DAZED_A), K(8,P(**dict(LOOSE, Spine=(14,-10,-6), Head=(-8,-8,10), ThighL=(-4,0,0), ShinL=(30,0,0), ThighR=(18,0,0), ShinR=(34,0,0))), hit_loc(0.04,0,-0.07)), K(16,DAZED_A, hit_loc(0,0,-0.1)), K(24,P(**dict(LOOSE, Spine=(14,10,-22), Head=(-14,8,10), ThighL=(-4,0,0), ShinL=(30,0,0), ThighR=(18,0,0), ShinR=(34,0,0))), hit_loc(-0.04,0,-0.07)), K(32,DAZED_A)]),
 "Knockdown": (36, False, [K(0,P(**HIGH)), K(5,P(**dict(HIGH, Head=(-38,0,12), Spine=(-14,0,-14), UpperArmL=(-20,0,-30), UpperArmR=(-20,0,30))), hit_loc(0,0.1,0), {"Root":(-8,0,0)}),
     K(14,DOWN, hit_loc(0,0.05,-0.15), {"Root":(-55,0,0)}), K(22,DOWN, {}, {"Root":(-88,0,0)}), K(26,DOWN, {}, {"Root":(-82,0,0)}), K(30,DOWN, {}, {"Root":(-88,0,0)}), K(36,DOWN, {}, {"Root":(-88,0,0)})]),
 "Down": (40, True, [K(0,DOWN, {}, {"Root":(-88,0,0)}), K(20,dict(DOWN, Spine=(-2,0,0), Head=(-6,0,0)), {}, {"Root":(-88,0,0)}), K(40,DOWN, {}, {"Root":(-88,0,0)})]),
 "GetUp": (36, False, [K(0,DOWN, {}, {"Root":(-88,0,0)}), K(12,dict(DOWN, Spine=(30,0,0), Head=(10,0,0), UpperArmL=(-40,0,-20), UpperArmR=(-40,0,20), ThighL=(-70,0,0), ShinL=(100,0,0), ThighR=(-40,0,0), ShinR=(110,0,0)), hit_loc(0,0,-0.3), {"Root":(-45,0,0)}),
     K(24,dict(P(**HIGH), Spine=(30,0,-10), ThighL=(-50,0,0), ShinL=(80,0,0), ThighR=(10,0,0), ShinR=(90,0,0)), hit_loc(0,0,-0.2), {"Root":(-8,0,0)}), K(36,P(**HIGH))]),
 # a wide V swung up from the side: shoulders skinned past ~145 degrees pinch and shade wrong
"Win": (40, True, [K(0,P(UpperArmL=(-8,132,0), ForearmL=(-10,26,0), UpperArmR=(-8,-132,0), ForearmR=(-10,-26,0), Spine=(-4,0,0), Head=(-8,0,0), ThighL=(0,0,0), ShinL=(0,0,0), ThighR=(0,0,0), ShinR=(0,0,0), Hips=(0,0,0))),
    K(10,P(UpperArmL=(-8,142,0), ForearmL=(-10,18,0), UpperArmR=(-8,-142,0), ForearmR=(-10,-18,0), Spine=(-4,0,0), Head=(-8,0,0), ThighL=(0,0,0), ShinL=(0,0,0), ThighR=(0,0,0), ShinR=(0,0,0), Hips=(0,0,0)), hit_loc(0,0,0.08)),
    K(20,P(UpperArmL=(-8,132,0), ForearmL=(-10,26,0), UpperArmR=(-8,-132,0), ForearmR=(-10,-26,0), Spine=(-4,0,0), Head=(-8,0,0), ThighL=(0,0,0), ShinL=(0,0,0), ThighR=(0,0,0), ShinR=(0,0,0), Hips=(0,0,0))),
    K(30,P(UpperArmL=(-8,142,0), ForearmL=(-10,18,0), UpperArmR=(-8,-142,0), ForearmR=(-10,-18,0), Spine=(-4,0,0), Head=(-8,0,0), ThighL=(0,0,0), ShinL=(0,0,0), ThighR=(0,0,0), ShinR=(0,0,0), Hips=(0,0,0)), hit_loc(0,0,0.08)),
    K(40,P(UpperArmL=(-8,132,0), ForearmL=(-10,26,0), UpperArmR=(-8,-132,0), ForearmR=(-10,-26,0), Spine=(-4,0,0), Head=(-8,0,0), ThighL=(0,0,0), ShinL=(0,0,0), ThighR=(0,0,0), ShinR=(0,0,0), Hips=(0,0,0)))]),
"Clinch": (24, True, [K(0,P(UpperArmL=(-50,0,-30), ForearmL=(-70,0,0), UpperArmR=(-50,0,30), ForearmR=(-70,0,0), Spine=(28,0,0), Head=(10,0,0))), K(12,P(UpperArmL=(-54,0,-30), ForearmL=(-74,0,0), UpperArmR=(-54,0,30), ForearmR=(-74,0,0), Spine=(32,0,0), Head=(12,0,0)), hit_loc(0,0,-0.02)), K(24,P(UpperArmL=(-50,0,-30), ForearmL=(-70,0,0), UpperArmR=(-50,0,30), ForearmR=(-70,0,0), Spine=(28,0,0), Head=(10,0,0)))]),
}

ACTS = {}

def key_all(frame):
    for n, o in J.items():
        o.keyframe_insert("rotation_euler", frame=frame)
        if n in ("Root", "Hips"): o.keyframe_insert("location", frame=frame)

def bake_clips():
    for o in J.values():
        if o.animation_data: o.animation_data_clear()
        o.animation_data_create()
    for a in list(bpy.data.actions): bpy.data.actions.remove(a)
    for name, (nf, loop, keys) in CLIPS.items():
        for n, o in J.items():
            o.animation_data.action = bpy.data.actions.new(name + "_" + n)
        for (f, pose, loc, rr) in keys:
            full = dict(pose); 
            for k, v in rr.items(): full[k] = v
            locs = dict(loc); 
            setpose(full, locs)
            if "Root" in DOWN_LOC and name in ("Knockdown", "Down", "GetUp"):
                pass
            key_all(f)
        for n, o in J.items():
            ACTS[(name, n)] = o.animation_data.action
            o.animation_data.action = None
    bpy.context.scene.render.fps = FPS
    bpy.context.scene.frame_start = 0; bpy.context.scene.frame_end = 40


def sample_all():
    """Evaluate every clip with Blender's own interpolation; returns json-ready dict (Blender space)."""
    sc = bpy.context.scene; out = {"fps": FPS, "joints": JN, "clips": {}}
    for name, (nf, loop, keys) in CLIPS.items():
        for n, o in J.items(): o.animation_data.action = ACTS[(name, n)]
        rot = []; loc = []
        for f in range(nf + 1):
            sc.frame_set(f)
            for n in JN:
                o = J[n]; q = o.rotation_euler.to_quaternion()
                rot += [round(q.x, 4), round(q.y, 4), round(q.z, 4), round(q.w, 4)]
            for n in ("Root", "Hips"):
                l = J[n].location; loc += [round(l.x, 4), round(l.y, 4), round(l.z, 4)]
        out["clips"][name] = {"n": nf + 1, "loop": loop, "rot": rot, "loc": loc}
    for o in J.values(): o.animation_data.action = None
    return out

if __name__ == "__main__":
    bake_clips()
    with open(os.path.join(HERE, "../../game/Assets/Resources/BoxerClips.json"), "w") as f:
        json.dump(sample_all(), f, separators=(",", ":"))

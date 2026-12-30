"""Offline contracts for gameplay timing and world-state regression fixes.

These tests inspect the C# call paths and independently exercise the numerical
contracts. A Unity Player probe is still required to prove in-game behaviour.
"""
from pathlib import Path
import math
import unittest

GAME = Path(__file__).resolve().parents[1] / "Albuquerque/Assets/Game"


def source(name):
    return (GAME / (name + ".cs")).read_text(encoding="utf-8-sig")


def body(text, marker):
    start = text.index(marker)
    start = text.index("{", start)
    depth = 1
    end = start + 1
    while depth:
        depth += (text[end] == "{") - (text[end] == "}")
        end += 1
    return text[start + 1:end - 1]


class GameplayStateRegressions(unittest.TestCase):
    def test_frame_elapsed_is_not_discarded_and_edges_are_single_use(self):
        walk = source("Walk")
        update = body(walk, "void Update()")
        self.assertIn("float elapsed=Time.deltaTime;", update)
        self.assertIn("SimulateFrame(elapsed)", update)
        frame = body(walk, "void SimulateFrame(float elapsed)")
        self.assertIn("Car.Advance(elapsed,elapsed)", frame)
        self.assertIn("Mathf.CeilToInt(elapsed/.05f)", frame)
        self.assertIn("float dt=elapsed/steps;", frame)
        self.assertIn("StepWalking(dt,i==0,elapsed)", frame)
        step = body(walk, "void StepWalking(float dt,bool edges,float elapsed)")
        self.assertIn("edges && (Probe.Active?Probe.UseHatch", step)
        self.assertIn("edges && (Probe.Active?Probe.Jump", step)
        self.assertIn("edges && (Probe.Active?Probe.ToggleQuiet", step)
        self.assertIn("Vector2 look=edges ? (Probe.Active ? TestLook :", step)
        self.assertIn("Cash.Advance(dt,", step)
        self.assertIn("Keys.Advance(dt,", step)
        self.assertIn("VehicleWorldPolicy.PickApproach", step)
        self.assertEqual(step.count("vehicles[approach].Approach(canEnter,dt,edges)"), 1)
        self.assertIn("driver=vehicles[approach]", step)
        self.assertIn("Health.Advance(dt,", step)
        for fps in (10, 15, 20, 30, 60, 144):
            elapsed = 1/fps
            steps = math.ceil(elapsed/.05)
            self.assertLessEqual(elapsed/steps, .05 + 1e-8)
            self.assertAlmostEqual(fps * steps * (elapsed/steps), 1)
            self.assertEqual(sum(i == 0 for i in range(steps)), 1)

    def test_long_drive_frame_stops_at_first_ejection_contact(self):
        dynamics = source("CarDynamics")
        loop = body(dynamics, "void Dynamics(")
        self.assertIn("if(crashClosing>0)break;", loop)
        self.assertIn("finalStep||crashClosing>0", body(dynamics, "void Integrate("))


    def test_reachable_money_not_hidden_by_unreachable_marker(self):
        pick = body(source("CashCarry"), "void LookForBundle()")
        self.assertIn("distance<best && distance<=2.5f && walk.Keys.Reachable(p)", pick)
        reachable = pick.index("distance<best && distance<=2.5f && walk.Keys.Reachable(p)")
        visible = pick.index("distance<closest")
        self.assertLess(reachable, visible)
        self.assertIn("nearby=b;", pick)
        self.assertIn("if(nearby!=null)marked=nearby;", pick)
        # A visible but unavailable nearer bundle must not block a farther
        # reachable one, whichever order the bundles were dropped.
        for bundles in [[(.16, False), (.64, True)], [(.64, True), (.16, False)]]:
            best, closest = math.inf, 2.65**2
            target, marker = None, None
            for distance, available in bundles:
                if distance < best and distance <= 2.5 and available:
                    best, target = distance, distance
                    continue
                if distance < closest:
                    closest, marker = distance, distance
            self.assertEqual(target, .64)

    def test_dropped_items_advance_independently_of_hero_state(self):
        walk = source("Walk")
        update = body(walk, "void Update()")
        for marker in ("Cash.AdvanceWorld(elapsed)", "Keys.AdvanceWorld(elapsed)"):
            self.assertIn(marker, update)
            self.assertLess(update.index(marker), update.index("SimulateFrame(elapsed)"))
        cash = source("CashCarry")
        self.assertIn("Fall(dt)", body(cash, "internal void AdvanceWorld(float dt)"))
        self.assertNotIn("Fall(dt)", body(cash, "internal void Advance("))
        keys = source("HouseKeys")
        self.assertIn("Fly(dt)", body(keys, "internal void AdvanceWorld(float dt)"))
        self.assertNotIn("Fly(dt)", body(keys, "internal void Advance("))

    def test_cash_teardown_guards_destroyed_unity_models(self):
        cleanup = body(source("CashCarry"), "public void Dispose()")
        self.assertIn("if(b!=null && b.Model)Object.Destroy(b.Model.gameObject);", cleanup)
        self.assertIn("if(held!=null && held.Model)Object.Destroy(held.Model.gameObject);", cleanup)
        self.assertIn("if(falling!=null && falling.Model)Object.Destroy(falling.Model.gameObject);", cleanup)
        self.assertIn("art.Dispose();", cleanup)
        probe = source("GameplayRegressionProbe")
        self.assertIn('GameObject.Find("Cash $7")', probe)
        self.assertIn("Destroy(looseCash);", probe)
        self.assertIn("!looseCash && cash.LooseCount==1", probe)
    def test_car_feedback_ticks_once_even_without_the_driver(self):
        update = body(source("Walk"), "void Update()")
        self.assertEqual(update.count("vehicle.WorldFeedback(elapsed)"), 1)
        self.assertEqual(update.count("vehicle.Coast(elapsed)"), 1)
        self.assertIn("foreach(var vehicle in vehicles)vehicle.WorldFeedback(elapsed)", update)
        self.assertIn("foreach(var vehicle in vehicles)vehicle.Coast(elapsed)", update)
        self.assertIn("finally", update)
        car = source("Car")
        for method in ("internal bool Approach(", "internal void Coast(", "internal void Advance("):
            self.assertNotIn("Feedback(dt)", body(car, method))
        world = body(car, "internal void WorldFeedback(float dt)")
        self.assertIn("hoodSteam?.TickHood(dt", world)
        self.assertIn("Feedback(dt)", world)
        self.assertNotIn("TickHood(", body(car, "internal void Coast("))

    def test_landmark_support_and_basement_flight_keep_actual_surface(self):
        keys = source("HouseKeys")
        self.assertIn("bool StableSurface(Collider surface)", keys)
        support = body(keys, "bool StableSurface(Collider surface)")
        self.assertIn("walk.Weapon.FixedSurface(surface)", support)
        self.assertIn('t.name=="Albuquerque landmarks"', support)
        self.assertIn("SaulOfficeDoor", support)
        self.assertIn("JesseGarageDoor", support)
        self.assertIn("StableSurface(sample.collider)", body(keys, "internal bool Support("))
        fly = body(keys, "void Fly(float dt)")
        self.assertIn("StableSurface(hit.collider)", fly)
        self.assertIn("Street.Limit", fly)
        self.assertNotIn("!lot ||", fly)

    def test_dust_counts_follow_requested_rate_not_render_frequency(self):
        late = body(source("Walk"), "void LateUpdate()")
        # LateUpdate ages the pedestrian pool. Vehicle emission instead uses
        # the full frame duration through WorldFeedback, including at 10 fps.
        self.assertIn("dust?.Tick(Mathf.Min(.05f,Time.deltaTime))", late)
        self.assertIn("vehicle.WorldFeedback(elapsed)", body(source("Walk"), "void Update()"))
        car = source("Car")
        self.assertIn("Feedback(dt);", body(car, "internal void WorldFeedback("))
        self.assertIn("dust.Vehicle(speed,slip,Running,Handbrake,brake>.08f,dt);",
                      body(car, "void Feedback("))
        self.assertIn("Car.View(Time.deltaTime)", late)
        vehicle = body(source("DesertDust"), "internal void Vehicle(")
        self.assertIn("wheelBudget[i] += dt * target;", vehicle)
        self.assertNotIn("Mathf.MoveTowards(wheelBudget[i], target", vehicle)
        self.assertNotIn("wheelBudget[i] += 0f", vehicle)
        for target in (.6, 4.8, 12.5, 28.7):
            counts = []
            for fps in (10, 30, 60, 144):
                budget = 0.0
                total = 0
                for _ in range(fps*10):
                    budget += target/fps
                    emit = int(budget)
                    budget -= emit
                    total += emit
                self.assertLessEqual(abs(total-target*10), 1)
                counts.append(total)
            self.assertLessEqual(max(counts)-min(counts), 1)

    def test_billboard_pools_keep_remainder_without_backlog_and_bounds_are_calculated_once(self):
        exhaust = source("CarExhaustVfx")
        emit = body(exhaust, "internal void Tick(")
        self.assertIn("while (budget[i] >= 1f && count < Capacity)", emit)
        self.assertIn("budget[i] = Mathf.Repeat(budget[i], 1f)", emit)
        hood = body(source("CarHoodSteam"), "internal void TickHood(")
        self.assertIn("float activeElapsed=Mathf.Min(dt,leakTime)", hood)
        self.assertIn("leakBudget+=activeElapsed", hood)
        self.assertIn("while(leakBudget>=1f && count<Capacity)", hood)
        self.assertNotIn("Mathf.Min(dt,.2f)", hood)
        for mesh in (exhaust, source("DesertDust")):
            rebuild = body(mesh, "void Rebuild()")
            self.assertIn("mesh.SetTriangles(indices, 0, true)", rebuild)
            self.assertNotIn("RecalculateBounds()", rebuild)
        for fps in (10, 30, 60):
            budget = 0.0
            for _ in range(fps*8):
                budget += 14/fps
                budget %= 1 # A full pool discards only whole unserved puffs
                self.assertLess(budget, 1)

    def test_vehicle_audio_releases_sources_but_keeps_shared_pcm(self):
        audio = source("CarAudio")
        self.assertIn("Resources.Load<AudioClip>", audio)
        self.assertNotIn("AudioClip.Create(", audio)
        dispose = body(audio, "public void Dispose()")
        self.assertIn("Object.Destroy(s)", dispose)
        self.assertIn("Object.Destroy(cabinFilter)", dispose)
        self.assertNotIn("Object.Destroy(clip)", dispose)
        self.assertNotIn("Object.Destroy(s.clip)", dispose)
        self.assertIn("if (disposed) return", dispose)

    def test_driver_fall_teardown_does_not_restore_missing_scene_objects(self):
        walk = body(source("Walk"), "void OnDestroy()")
        self.assertIn("Fall?.Dispose()", walk)
        dispose = body(source("DriverFall"), "internal void Dispose()")
        self.assertIn("Time.fixedDeltaTime=savedFixed", dispose)
        self.assertIn("RestoreBlur()", dispose)
        self.assertIn("ReleaseResources()", dispose)
        self.assertNotIn("walk.", dispose)
        self.assertNotIn("b.Bone", dispose)
        release = body(source("DriverFall"), "void ReleaseResources()")
        self.assertIn("if(root)Object.Destroy(root)", release)
        self.assertIn("if(roadContact)Object.Destroy(roadContact)", release)

    def test_remote_interior_jump_uses_authored_floors_not_parking_lots(self):
        walk = source("Walk")
        self.assertIn("Interior=new WorldInterior();", walk)
        self.assertIn("Interior.At(position)==InteriorKind.Outside", walk)
        region = source("WorldInterior")
        build = body(region, "internal WorldInterior()")
        self.assertIn("Physics.SyncTransforms()", build)
        self.assertLess(build.index("Physics.SyncTransforms()"), build.index('Add("Jesse Pinkman house site"'))
        self.assertIn("!HousePlan.Outside(position.x,position.z)", region)
        self.assertIn('"COL_Finish_"', region)
        self.assertIn('"COL_Stair_"', region)
        self.assertIn('"_Ramp"', region)
        self.assertIn('name=="COL_Floor"', region)
        self.assertIn('name=="COL_LobbySlab"', region)
        self.assertIn('name=="COL_TunnelSlab"', region)
        self.assertIn("bounds.Contains(position)", region)
        self.assertIn("!box.enabled || box.isTrigger || box.gameObject.layer!=0", region)
        landmarks = GAME.parent / "Resources/Landmarks"
        for file, names in {
            "JesseHouse": ("COL_Finish_BasementRoom", "COL_Finish_Garage", "COL_Stair_Basement_Ramp", "COL_A20_Front_Porch_Slab"),
            "SaulOffice": ("COL_Floor", "COL_Roof"),
            "A1ACarWash": ("COL_LobbySlab", "COL_TunnelSlab", "COL_A1A_LotSlab_South"),
        }.items():
            prefab = (landmarks / (file + ".prefab")).read_text(encoding="utf-8-sig")
            for name in names:
                self.assertIn("m_Name: " + name, prefab)

    def test_local_room_ambience_does_not_follow_the_player_across_abq(self):
        room = (GAME.parent / "Audio/RoomSound.cs").read_text(encoding="utf-8-sig")
        awake = body(room, "void Awake()")
        for name in ("Room tone", "Street", "Passing car", "Mantel clock", "Finches"):
            line = next(line for line in awake.splitlines() if '"' + name + '"' in line)
            self.assertIn("local: true", line)
        for name in ("Left shoe", "Right shoe", "Water", "Body and board"):
            line = next(line for line in awake.splitlines() if '"' + name + '"' in line)
            self.assertNotIn("local: true", line)
        fade = body(room, "bool RefreshLocalAmbience()")
        self.assertIn("source.volume = gain * weight", fade)
        self.assertIn("source.Pause()", fade)
        self.assertIn("source.UnPause()", fade)
        self.assertIn("source.Stop()", fade)
        update = body(room, "void Update()")
        self.assertIn("if (audible) clock.PlayOneShot", update)
        self.assertIn("if (audible) finches.PlayOneShot", update)
        self.assertIn("if (audible) traffic.Play()", update)
        # Preserve the old mix near Walter's house, but exactly zero gain at
        # the remote landmark coordinates, regardless of spatialBlend.
        for distance, expected in ((0, 1), (30, 1), (40, .5), (50, 0), (10620, 0)):
            t = max(0, min(1, (distance - 30) / 20))
            self.assertAlmostEqual(1 - t*t*(3 - 2*t), expected)
        self.assertIn("motion.OnStep-=sound.Step", body(source("Walk"), "void OnDestroy()"))

    def test_runtime_probe_uses_real_update_input_and_elapsed_measurement(self):
        probe = source("GameplayRegressionProbe")
        self.assertIn("Application.targetFrameRate=10", probe)
        self.assertIn("Time.realtimeSinceStartupAsDouble", probe)
        self.assertIn("InputVector=Vector2.up", probe)
        self.assertIn("cash.Drop()", probe)
        self.assertIn("DropKeys=true", probe)
        self.assertIn("walker.Interior.At", probe)
        self.assertIn("car.Occupied", probe)
        self.assertIn("exhaust.enabled", probe)
        self.assertIn("Application.Quit(failed?1:0)", probe)
        self.assertNotIn(".AdvanceWorld(", probe)
        self.assertNotIn(".WorldFeedback(", probe)


if __name__ == "__main__":
    unittest.main()

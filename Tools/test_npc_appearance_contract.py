"""Static entry/ownership contracts supplement the standalone NPC GPU probe."""
import unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
def game(name):return (ROOT/'Albuquerque/Assets/Game'/name).read_text(encoding='utf-8-sig')
def ui(name):return (ROOT/'Albuquerque/Assets/Interface'/name).read_text(encoding='utf-8-sig')
class AppearanceContract(unittest.TestCase):
 def test_f5_routes_before_story_inputs(self):
  menu=ui('PauseMenu.cs'); selectors=ui('PauseMenu.Appearance.cs')
  self.assertLess(menu.index('HandleAppearanceInput(probeKey)'),menu.index('Selector.HandleKeys()'))
  self.assertLess(menu.index('HandleAppearanceInput(probeKey)'),menu.index('AdvanceMapNavigation();'))
  self.assertIn('if(walker.NpcSandbox)',selectors)
  self.assertIn('KeyCode.F5',selectors)
 def test_sandbox_world_and_identity_are_isolated(self):
  walk=game('Walk.cs'); cast=game('CastAppearances.cs'); sandbox=game('Walk.Appearance.cs')
  self.assertLess(walk.index('AdvanceNpcSandbox(elapsed)'),walk.index('Weapon.AdvanceDrop('))
  self.assertIn('npcReturn=CurrentCheckpoint',sandbox)
  self.assertIn('Relocate(checkpoint)',sandbox)
  self.assertNotIn('heroSession.Remember(',sandbox)
  self.assertNotIn('IsJesse =',cast)
  self.assertNotIn('PlayerPrefs',sandbox)
 def test_independent_rigs_namespaced(self):
  cast=game('CastAppearances.cs'); motion=(ROOT/'Albuquerque/Assets/Actor/WalterMotion.cs').read_text(encoding='utf-8-sig')
  self.assertIn('NPC_',cast)
  self.assertIn('ConfigureSandboxRig',cast)
  self.assertIn('NpcFootContact',motion)
  self.assertIn('sandboxRig',motion)
if __name__=='__main__':unittest.main()

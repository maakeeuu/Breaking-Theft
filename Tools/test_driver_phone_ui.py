"""Offline checks for driver's handset permissions, UI routing and layout.

These do not replace the opt-in Unity player/rig test.
"""
from pathlib import Path
import itertools
import re
import unittest

UI = Path(__file__).resolve().parents[1] / "Albuquerque/Assets/Interface"


class DriverPhoneUI(unittest.TestCase):
    def test_actual_permission_expression(self):
        src = (UI/'PauseMenu.cs').read_text()
        expr = src.split('bool CanUsePhone =>', 1)[1].split(';', 1)[0].strip()
        names = ('AppearanceControlLocked','Paused','UsingHatch','Choosing','Keys.Busy','Cash.Busy','car.Seated','car.Occupied','HandsBusy','FurniturePhoneAllowed')
        # Substitute all identifiers before evaluating this restricted boolean expression.
        parts = re.findall(r'&&|\|\||!|\(|\)|[\w.]+', expr)
        self.assertEqual(''.join(parts), re.sub(r'\s','',expr))
        for state in ('parked','entering','driving','leaving'):
            for flags in itertools.product((False,True),repeat=8):
                appearance,paused,hatch,choosing,keys,cash,hands,furniture=flags
                data=dict(zip(names,(appearance,paused,hatch,choosing,keys,cash,state=='driving',state!='parked',hands,furniture)))
                operators={'!':'not','&&':'and','||':'or','(':'(',')':')'}
                python=' '.join(operators[k] if k in operators else str(data[k]) for k in parts)
                permitted=eval(python,{'__builtins__':{}},{})
                expected=not (appearance or paused or hatch or choosing or keys or cash) and (state=='driving' or (state=='parked' and (not hands or furniture)))
                self.assertEqual(permitted,expected,(state,flags))

    def test_production_menu_routes_handset_before_pause_without_equipping(self):
        src=(UI/'PauseMenu.cs').read_text()
        update=src.split('void Update()',1)[1].split('void DragSlider',1)[0]
        self.assertLess(update.index('TestPhoneKey=KeyCode.None'), update.index('if(!Paused&&player)'))
        tool=update.split('if (!probe && !Paused',1)[1].split('if (CanUsePhone',1)[0]
        self.assertIn('!car.Occupied', tool)
        self.assertIn('Wheel.HandleKeys() || Selector.HandleKeys()',tool)
        self.assertLess(update.index('CanUsePhone && Phone.HandleKeys'),update.index('Hit(KeyCode.Escape)'))
        self.assertIn('bool ready=CanUsePhone && !Phone.Open',src)
        handle=(UI/'Handset.cs').read_text().split('public bool HandleKeys(',1)[1].split('void SyncOwner',1)[0]
        self.assertEqual(handle.count('Input.GetKeyDown'),1)
        self.assertIn('probeKey==KeyCode.None ? Input.GetKeyDown(key) : probeKey==key',handle)
        for key in ('P','UpArrow','DownArrow','LeftArrow','RightArrow','Return','Backspace','Escape'):
            self.assertIn('Down(KeyCode.'+key+')',handle)
        for car_key in ('W','A','S','D','Space','Q','R','B','E','X','I','L','C'):
            self.assertNotIn('Down(KeyCode.'+car_key+')',handle)

    def test_dashboard_damage_text_removed_and_instruments_clear_both_phones(self):
        view=(UI/'CarView.cs').read_text()
        self.assertNotIn('car.Condition', view)
        self.assertNotIn('hudCondition', view)
        dash=view.split('void DrawDashboard()',1)[1].split('void TurnArrow',1)[0]
        self.assertIn('Phone.Open || Phone.Visible ? 370 : sw-354',dash)
        self.assertIn('car.Gear',dash)
        self.assertIn('car.Rpm',dash)
        self.assertIn('Mathf.Abs(car.Speed)*3.6f',dash)
        # Exact right-lower plate geometry used by Draw and the existing minimap.
        for w,h in ((960,540),(1280,720),(1920,1080),(1024,768),(2560,1080),(1080,1920)):
            scale=max(.1,min(w/1420,h/1080))
            mini_right=354*scale
            dash_left,dash_right=370*scale,661*scale
            self.assertLess(mini_right,dash_left)
            for touch in (False,True):
                for reading in (0,1):
                    height=min(w*.79,h*.73,max(494,h*(.58+.14*reading)))
                    unit=height/1250 if touch else round(height*.25)/300
                    plate_w=(650 if touch else 480)*unit
                    left=round(w-plate_w-.029*w)-round(2*unit) # worst ring vibration
                    self.assertLess(dash_right,left,(w,h,touch,reading))
        self.assertIn('"P / Esc   Убрать телефон"',dash)


if __name__ == '__main__':
    unittest.main()

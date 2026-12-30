studio.menu.addMenuItem({
    name:"Ducati 848\\Audition RPM and Load (20 seconds)",
    execute:function(){
        var e=studio.project.lookup("event:/Ducati848/Engine");
        if(!e){studio.system.message("Ducati Engine event was not found.");return;}
        var p={}; e.getParameterPresets().forEach(function(x){p[x.presetOwner.name]=x;});
        if(!p.RPM||!p.Load){studio.system.message("RPM/Load parameters missing.");return;}
        e.stopImmediate();e.setCursorPosition(p.RPM,1300);e.setCursorPosition(p.Load,-1);
        studio.window.navigateTo(e);
        studio.ui.showModelessDialog({
            windowTitle:"Ducati 848 | Actual Studio audition",
            windowWidth:330,windowHeight:140,
            widgetType:studio.ui.widgetType.Layout,layout:studio.ui.layoutType.VBoxLayout,spacing:9,
            items:[
                {widgetType:studio.ui.widgetType.Label,widgetId:"stage",text:"Waiting for actual Engine playback. Press Play in Event Editor.",wordWrap:true},
                {widgetType:studio.ui.widgetType.Label,widgetId:"values",text:"RPM 1300 | Load -1"}
            ],
            onConstructed:function(){this.e=e;this.r=p.RPM;this.l=p.Load;this.started=0;this.trace=[];this.timerId=this.startTimer(25);},
            onTimerEvent:function(id){
                if(id!==this.timerId)return;
                if(!this.started){
                    if(!this.e.isPlaying())return;
                    this.started=Date.now();
                }
                var t=(Date.now()-this.started)/1000, rpm=1300,load=-1,phase="";
                if(t<1){phase="Idle";}
                else if(t<5){phase="Coast RPM ramp";rpm=1300+(10800-1300)*(t-1)/4;}
                else if(t<9){phase="Measured medium RPM sweep";rpm=10800-(10800-2500)*(t-5)/4;load=.55;}
                else if(t<13){phase="WOT RPM sweep";rpm=2500+(10800-2500)*(t-9)/4;load=1;}
                else if(t<14){phase="Settle at 6500";rpm=10800-(10800-6500)*(t-13);load=1;}
                else if(t<17){phase="Fixed RPM load WOT > coast > medium";rpm=6500;load=t<15.5?1-2*(t-14)/1.5:-1+1.55*(t-15.5)/1.5;}
                else if(t<20){phase="Coast down to idle";rpm=6500-(6500-1300)*(t-17)/3;load=.55-1.55*(t-17)/3;}
                else {
                    this.e.setCursorPosition(this.r,1300);this.e.setCursorPosition(this.l,-1);
                    this.e.stopNonImmediate();
                    var path=String(studio.project.filePath||studio.project.filepath).replace(/\\/g,"/");
                    path=path.substr(0,path.lastIndexOf("/"))+"/AuditionParameterTrace.json";
                    var f=studio.system.getFile(path);
                    if(f.open(studio.system.openMode.WriteOnly)){f.writeText(JSON.stringify(this.trace,null,2));f.close();}
                    this.findWidget("stage").setText(f.size()>0?"Completed native Studio ramp. Trace saved beside project.":"Completed native Studio ramp. Trace file unavailable.");
                    this.findWidget("values").setText("Stop | RPM 1300");
                    this.killTimer(this.timerId);return;
                }
                this.e.setCursorPosition(this.r,rpm);this.e.setCursorPosition(this.l,load);
                this.findWidget("stage").setText(phase);
                this.findWidget("values").setText("RPM "+Math.round(rpm)+" | Load "+load.toFixed(2));
                this.trace.push({seconds:t,rpm_target:rpm,load_target:load,rpm_playhead:this.e.getPlayheadPosition(this.r),load_playhead:this.e.getPlayheadPosition(this.l),playing:this.e.isPlaying()});
            }
        });
        // The native event transport is intentionally used for playback; this
        // script only drives actual Studio parameter cursors after Play.
    }
});

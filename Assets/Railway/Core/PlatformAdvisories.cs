using System;
using System.Collections.Generic;
namespace ModelRailway
{
    public static class PlatformAdvisories
    {
        public const double SampleStepMm=5;
        public static List<ClearanceFinding> Inspect(LayoutSession session,double thresholdMm)
        {
            var result=new List<ClearanceFinding>();
            foreach(var platform in session.scenics)
            {
                if(platform.Definition.visualKind!="platform"&&platform.Definition.visualKind!="platform-ramp")continue;
                foreach(var track in session.layout.tracks)
                {
                    double best=double.PositiveInfinity;MmPoint closest=default;int bestRoute=0;
                    for(int route=0;route<track.spec.RouteCount;route++)
                    {
                        double length=track.RouteLength(route);int steps=Math.Max(1,(int)Math.Ceiling(length/SampleStepMm));
                        for(int i=0;i<=steps;i++) {
                            var p=track.Point(length*i/steps,route);var local=(p-platform.Position).Rotate(-platform.yawRadians);
                            double dx=Math.Max(0,Math.Abs(local.x)-platform.Definition.widthMm/2),dz=Math.Max(0,Math.Abs(local.z)-platform.Definition.lengthMm/2);
                            double gap=Math.Sqrt(dx*dx+dz*dz);if(gap>=best)continue;best=gap;closest=p;bestRoute=route;
                        }
                    }
                    // Include the sampling uncertainty at the threshold boundary.
                    if(best>thresholdMm+SampleStepMm/2)continue;
                    result.Add(new ClearanceFinding{firstTrackId=track.id,secondTrackId=platform.id,distanceMm=best,location=closest,
                        message=platform.Definition.label+" to track route "+bestRoute+": sampled centreline-to-footprint gap. Samples ≤5 mm apart; true minimum may be up to 2.5 mm smaller. Ignores height, gauge, vehicle width, overhang and swept paths; not vehicle-clearance certification."});
                }
            }
            return result;
        }
    }
}

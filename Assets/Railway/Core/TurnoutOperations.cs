using System;
using System.Collections.Generic;
namespace ModelRailway
{
    public static class TurnoutOperations
    {
        public static bool Occupied(TrackModel point,IEnumerable<RollingStockModel> stock)
        {
            foreach(var vehicle in stock)
            {
                if(!vehicle.placed)continue;if(vehicle.cursor.track==point)return true;
                double extent=vehicle.CouplingSpanMm/2;
                foreach(var bogie in vehicle.bogies)foreach(double offset in bogie.AxleOffsets())extent=Math.Max(extent,Math.Abs(offset));
                // A body or coupler can overhang a closed heel even though wheel traversal is blocked there.
                foreach(var link in point.links)
                {
                    if(!link.HasValue)continue;var adjacent=link.Value;int route=adjacent.end==0?adjacent.track.selectedRoute:adjacent.end==2?1:0;
                    var boundary=new TrackCursor(adjacent.track,adjacent.end==0?0:adjacent.track.spec.RouteLength(route),1,route);
                    if(RailPath.Distance(vehicle.cursor,boundary,extent,out _))return true;
                }
                int samples=Math.Max(2,(int)Math.Ceiling(extent*2/5));
                for(int i=0;i<=samples;i++)if(vehicle.cursor.Offset(-extent+2*extent*i/samples,out var at)&&at.track==point)return true;
            }
            return false;
        }
        public static bool Toggle(TrackModel point,IEnumerable<RollingStockModel> stock)
        {if(!point.spec.IsPoint||Occupied(point,stock))return false;point.selectedRoute=1-point.selectedRoute;return true;}
    }
}

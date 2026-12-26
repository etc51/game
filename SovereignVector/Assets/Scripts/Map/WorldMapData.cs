using System;

namespace SovereignVector.Map
{
    [Serializable]
    public sealed class WorldMapData
    {
        public WorldMapCountryData[] countries;
    }

    [Serializable]
    public sealed class WorldMapCountryData
    {
        public string iso3;
        public string nameRu;
        public string nameEn;
        public float labelLongitude;
        public float labelLatitude;
        public WorldMapPolygonData[] polygons;
    }

    [Serializable]
    public sealed class WorldMapPolygonData
    {
        public WorldMapPointData[] points;
    }

    [Serializable]
    public sealed class WorldMapPointData
    {
        public float x;
        public float y;
    }
}

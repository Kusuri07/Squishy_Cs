using System;
using System.Collections.Generic;

namespace Squishy
{
    /// <summary>
    /// JSON schema compatible with the web app's project export
    /// (elastic-2d). Same keys, same semantics — a file saved by the
    /// web editor loads here, and vice-versa.
    /// </summary>
    [Serializable]
    public class ProjectData
    {
        public const int CurrentVersion = 1;

        public string app = "elastic-2d";
        public int version = CurrentVersion;
        public string savedAt;

        /// <summary>Data URL: "data:image/png;base64,...."</summary>
        public string image;
        public string imageName;

        public List<RegionData> regions = new List<RegionData>();
        public Settings settings = new Settings();

        [Serializable]
        public class Settings
        {
            public string part = "custom";
            public int customVal = 50;
            public int dragPct = 40;
            public int numSubsteps = 10;
        }
    }
}

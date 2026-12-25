using System.Collections.Generic;

namespace PodFlow.Models
{
    public class Playlist
    {
        public string Title { get; set; }
        public bool IsMaster { get; set; }
        public bool IsPodcast { get; set; }
        public List<int> TrackIds { get; set; }

        public int TrackCount
        {
            get { return TrackIds != null ? TrackIds.Count : 0; }
        }

        public Playlist()
        {
            TrackIds = new List<int>();
            Title = "Playlist";
            IsMaster = false;
        }

        public Playlist(string title, bool isMaster = false)
        {
            Title = title;
            IsMaster = isMaster;
            TrackIds = new List<int>();
        }
    }
}

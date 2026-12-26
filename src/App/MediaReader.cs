using System;
using System.Threading;
using Windows.Media.Control;

namespace Mx5500Lcd.App
{
    // Reads what is playing from Windows' media sessions (the same source as the volume flyout):
    // browsers, Spotify and most players publish there.
    public class MediaReader : IMediaSource
    {
        GlobalSystemMediaTransportControlsSessionManager manager;

        // Null when nothing is playing. Throws when Windows does not answer.
        public Track Current()
        {
            if (manager == null) manager = Wait(GlobalSystemMediaTransportControlsSessionManager.RequestAsync());
            GlobalSystemMediaTransportControlsSession session = manager.GetCurrentSession();
            if (session == null) return null;
            if (session.GetPlaybackInfo().PlaybackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing) return null;
            GlobalSystemMediaTransportControlsSessionMediaProperties properties = Wait(session.TryGetMediaPropertiesAsync());
            if (properties == null || string.IsNullOrEmpty(properties.Title)) return null;

            Track track = new Track();
            track.Artist = properties.Artist ?? "";
            track.Title = properties.Title;

            // A live stream reports no length; then Position and Duration stay null.
            GlobalSystemMediaTransportControlsSessionTimelineProperties timeline = session.GetTimelineProperties();
            double length = (timeline.EndTime - timeline.StartTime).TotalSeconds;
            if (length >= 1)
            {
                // Position is a snapshot taken at LastUpdatedTime; the player keeps going after it.
                double position = timeline.Position.TotalSeconds + (DateTimeOffset.Now - timeline.LastUpdatedTime).TotalSeconds;
                track.Duration = (int)length;
                track.Position = (int)Math.Max(0, Math.Min(length, position));
            }
            return track;
        }

        // Polls the operation instead of awaiting it: the task adapters in System.Runtime.WindowsRuntime
        // only compile against the Windows SDK, which this project does not require.
        static T Wait<T>(Windows.Foundation.IAsyncOperation<T> operation)
        {
            DateTime end = DateTime.UtcNow.AddSeconds(5);
            while (operation.Status == Windows.Foundation.AsyncStatus.Started)
            {
                if (DateTime.UtcNow > end) throw new TimeoutException("Windows did not answer the media session request");
                Thread.Sleep(5);
            }
            if (operation.Status != Windows.Foundation.AsyncStatus.Completed)
                throw new InvalidOperationException("The media session request ended as " + operation.Status);
            return operation.GetResults();
        }
    }
}

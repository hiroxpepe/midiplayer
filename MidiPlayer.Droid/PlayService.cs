/*
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 2 of the License, or
 * (at your option) any later version.
 * 
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 * 
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <https://www.gnu.org/licenses/>.
 */

#nullable enable

using System;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;

namespace MidiPlayer.Droid {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// keeps the app alive while a song plays with the screen off, or under another app.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    [Service(Exported = false, ForegroundServiceType = ForegroundService.TypeMediaPlayback)]
    public class PlayService : Service {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Const [nouns]

        const int NOTICE_ID = 1;
        const string CHANNEL_ID = "midiplayer_play";

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // Fields

        PowerManager.WakeLock? _wake_lock;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public Methods [verb]

        public override IBinder? OnBind(Intent? intent) {
            return null;
        }

        public override StartCommandResult OnStartCommand(Intent? intent, StartCommandFlags flags, int startId) {
            var manager = (NotificationManager?) GetSystemService(NotificationService);
            manager?.CreateNotificationChannel(new NotificationChannel(CHANNEL_ID, "Play", NotificationImportance.Low));
            var pending = PendingIntent.GetActivity(this, 0, new Intent(this, typeof(MainActivity)), PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent);
            var notice = new Notification.Builder(this, CHANNEL_ID)
                .SetContentTitle("MidiPlayer")
                .SetContentText("playing")
                .SetSmallIcon(Android.Resource.Drawable.IcMediaPlay)
                .SetContentIntent(pending)
                .SetOngoing(true)
                .Build();
            StartForeground(NOTICE_ID, notice, ForegroundService.TypeMediaPlayback);
            if (_wake_lock == null) {
                var power = (PowerManager?) GetSystemService(PowerService);
                _wake_lock = power?.NewWakeLock(WakeLockFlags.Partial, "MidiPlayer::play");
                _wake_lock?.Acquire();
            }
            return StartCommandResult.NotSticky;
        }

        public override void OnDestroy() {
            if (_wake_lock != null && _wake_lock.IsHeld) { _wake_lock.Release(); }
            _wake_lock = null;
            base.OnDestroy();
        }
    }
}

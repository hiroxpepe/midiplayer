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
using System.IO;

namespace MidiPlayer {
    ///////////////////////////////////////////////////////////////////////////////////////////////////
    // public Classes

    /// <summary>
    /// the log: one line for each message, in a file of the day.
    /// </summary>
    /// <author>
    /// h.adachi (STUDIO MeowToon)
    /// </author>
    public static class Log {
        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Fields

        static readonly object LOCK = new();
        static string? _dir;

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // public static Methods [verb]

        /// <summary>
        /// says where the files go. with no call of this, nothing is written.
        /// </summary>
        public static void Open(string dir) {
            Directory.CreateDirectory(path: dir);
            _dir = dir;
        }

        public static void Error(string target) => write(level: "ERROR", target: target);

        public static void Warn(string target) => write(level: "WARN", target: target);

        public static void Info(string target) => write(level: "INFO", target: target);

        ///////////////////////////////////////////////////////////////////////////////////////////////
        // private static Methods [verb]

        static void write(string level, string target) {
            if (_dir is null) { return; }
            var now = DateTime.Now;
            lock (LOCK) {
                try {
                    File.AppendAllText(path: Path.Combine(_dir, $"app-{now:yyyy-MM-dd}.log"), contents: $"{now:HH:mm:ss.fff} [{level}] {target}{Environment.NewLine}");
                } catch (IOException) {
                    // a log that can not be written stops no song.
                }
            }
        }
    }
}

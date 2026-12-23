/*
 * Copyright (c) 2026, Sjofn LLC.
 * All rights reserved.
 *
 * - Redistribution and use in source and binary forms, with or without
 *   modification, are permitted provided that the following conditions are met:
 *
 * - Redistributions of source code must retain the above copyright notice, this
 *   list of conditions and the following disclaimer.
 * - Neither the name of the openmetaverse.co nor the names
 *   of its contributors may be used to endorse or promote products derived from
 *   this software without specific prior written permission.
 *
 * THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
 * AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
 * IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE
 * ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR CONTRIBUTORS BE
 * LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR
 * CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF
 * SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS
 * INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN
 * CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE)
 * ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE
 * POSSIBILITY OF SUCH DAMAGE.
 */

using System;
using System.Threading;
using LibreMetaverse.Packets;

namespace LibreMetaverse
{
    /// <summary>Viewer game-control mode; determines the meaning of mode axes and mode buttons</summary>
    public enum GameControlMode : byte
    {
        Avatar = 0,
        Mouselook = 1,
        Flycam = 2,
        /// <summary>Avatar is sitting, or controls have been taken</summary>
        Captive = 3,
        /// <summary>Game controller drives the mouse cursor</summary>
        Cursor = 4
    }

    /// <summary>Canonical gamepad buttons; also used for mode buttons, whose bits match their default canonical button</summary>
    [Flags]
    public enum GameControlButtons : uint
    {
        None = 0,
        South = 1u << 0,
        East = 1u << 1,
        West = 1u << 2,
        North = 1u << 3,
        Select = 1u << 4,
        Home = 1u << 5,
        Start = 1u << 6,
        LeftStick = 1u << 7,
        RightStick = 1u << 8,
        LeftShoulder = 1u << 9,
        RightShoulder = 1u << 10,
        DpadUp = 1u << 11,
        DpadDown = 1u << 12,
        DpadLeft = 1u << 13,
        DpadRight = 1u << 14,
        Misc1 = 1u << 15,
        Paddle1 = 1u << 16,
        Paddle2 = 1u << 17,
        Paddle3 = 1u << 18,
        Paddle4 = 1u << 19,
        Touchpad = 1u << 20
    }

    /// <summary>Indices into <see cref="GameControlState.Axes"/></summary>
    public enum GameControlAxis : byte
    {
        LeftX = 0,
        LeftY = 1,
        RightX = 2,
        RightY = 3,
        LeftTrigger = 4,
        RightTrigger = 5
    }

    /// <summary>Indices into <see cref="GameControlState.ModeAxes"/> for Avatar, Mouselook and Captive modes</summary>
    public enum GameControlModeAxis : byte
    {
        Strafe = 0,
        Advance = 1,
        Turn = 2,
        Look = 3,
        Rise = 4
    }

    /// <summary>Indices into <see cref="GameControlState.ModeAxes"/> for Flycam mode</summary>
    public enum GameControlFlycamAxis : byte
    {
        Truck = 0,
        Dolly = 1,
        Pan = 2,
        Tilt = 3,
        Boom = 4,
        Roll = 5,
        Zoom = 6
    }

    /// <summary>Indices into <see cref="GameControlState.ModeAxes"/> for Cursor mode</summary>
    public enum GameControlCursorAxis : byte
    {
        /// <summary>Value driving horizontal cursor motion</summary>
        DX = 0,
        /// <summary>Value driving vertical cursor motion</summary>
        DY = 1,
        /// <summary>Cursor X position in pixels</summary>
        PX = 2,
        /// <summary>Cursor Y position in pixels</summary>
        PY = 3,
        /// <summary>Cursor X position normalized, [0.0, 1.0] mapped to [0, 32767]</summary>
        NX = 4,
        /// <summary>Cursor Y position normalized, [0.0, 1.0] mapped to [0, 32767]</summary>
        NY = 5
    }

    /// <summary>Game controller state sent to the simulator in a GameControlData packet</summary>
    public class GameControlState
    {
        /// <summary>Maximum number of canonical axes the simulator accepts</summary>
        public const int MaxAxes = 6;
        /// <summary>Maximum number of mode axes the simulator accepts</summary>
        public const int MaxModeAxes = 7;

        public GameControlMode Mode { get; set; }
        /// <summary>Canonical axis values indexed by <see cref="GameControlAxis"/>; omitted values are treated as zero</summary>
        public short[] Axes { get; set; } = Array.Empty<short>();
        public GameControlButtons Buttons { get; set; }
        /// <summary>Semantic axis values whose meaning depends on <see cref="Mode"/>; omitted values are treated as zero</summary>
        public short[] ModeAxes { get; set; } = Array.Empty<short>();
        public GameControlButtons ModeButtons { get; set; }
    }

    public partial class AgentManager
    {
        private int gameControlSequence;

        /// <summary>Send game controller state to the simulator</summary>
        /// <param name="state">Controller state to send</param>
        /// <param name="simulator">Target simulator, or null for the current simulator</param>
        public void SendGameControlData(GameControlState state, Simulator? simulator = null)
        {
            if (state == null) { throw new ArgumentNullException(nameof(state)); }

            var packet = BuildGameControlDataPacket(state);
            if (simulator == null)
            {
                Client.Network.SendPacket(packet);
            }
            else
            {
                Client.Network.SendPacket(packet, simulator);
            }
        }

        internal GameControlDataPacket BuildGameControlDataPacket(GameControlState state)
        {
            var packet = new GameControlDataPacket
            {
                Header = { Reliable = false },
                AgentData =
                {
                    AgentID = Client.Self.AgentID,
                    SessionID = Client.Self.SessionID,
                    // Sequence lets the simulator drop late out-of-order arrivals; wraps after 255
                    Packet = (byte)Interlocked.Increment(ref gameControlSequence),
                    ActionMode = (byte)state.Mode
                }
            };

            var axes = state.Axes ?? Array.Empty<short>();
            packet.Axes = new GameControlDataPacket.AxesBlock[Math.Min(axes.Length, GameControlState.MaxAxes)];
            for (int i = 0; i < packet.Axes.Length; i++)
            {
                packet.Axes[i] = new GameControlDataPacket.AxesBlock { Value = axes[i] };
            }

            var modeAxes = state.ModeAxes ?? Array.Empty<short>();
            packet.ModeAxes = new GameControlDataPacket.ModeAxesBlock[Math.Min(modeAxes.Length, GameControlState.MaxModeAxes)];
            for (int i = 0; i < packet.ModeAxes.Length; i++)
            {
                packet.ModeAxes[i] = new GameControlDataPacket.ModeAxesBlock { Value = modeAxes[i] };
            }

            packet.Buttons = state.Buttons == GameControlButtons.None
                ? Array.Empty<GameControlDataPacket.ButtonsBlock>()
                : new[] { new GameControlDataPacket.ButtonsBlock { Flags = (uint)state.Buttons } };

            packet.ModeButtons = state.ModeButtons == GameControlButtons.None
                ? Array.Empty<GameControlDataPacket.ModeButtonsBlock>()
                : new[] { new GameControlDataPacket.ModeButtonsBlock { Flags = (uint)state.ModeButtons } };

            return packet;
        }
    }
}

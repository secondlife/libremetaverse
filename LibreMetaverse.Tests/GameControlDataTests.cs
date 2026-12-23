/*
 * Copyright (c) 2026, Sjofn LLC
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
using LibreMetaverse.Packets;
using NUnit.Framework;

namespace LibreMetaverse.Tests
{
    [TestFixture]
    public class GameControlDataTests
    {
        private GridClient _client = null!;

        [SetUp]
        public void SetUp() => _client = new GridClient();

        [TearDown]
        public void TearDown() => _client.Dispose();

        private static GameControlDataPacket RoundTrip(GameControlDataPacket packet)
        {
            var bytes = packet.ToBytes();
            var encoded = new byte[bytes.Length * 2];
            int end = Helpers.ZeroEncode(bytes, bytes.Length, encoded) - 1;
            var parsed = Packet.BuildPacket(encoded, ref end, new byte[encoded.Length * 2]);
            Assert.That(parsed, Is.InstanceOf<GameControlDataPacket>());
            return (GameControlDataPacket)parsed;
        }

        [Test]
        public void BuildPacket_RoundTripsAllFields()
        {
            var state = new GameControlState
            {
                Mode = GameControlMode.Flycam,
                Axes = new short[] { 100, -200, 300, -400, 500, 32767 },
                Buttons = GameControlButtons.South | GameControlButtons.Touchpad,
                ModeAxes = new short[] { 1, 2, 3, 4, 5, 6, -32768 },
                ModeButtons = GameControlButtons.RightStick
            };

            var parsed = RoundTrip(_client.Self.BuildGameControlDataPacket(state));

            Assert.That(parsed.AgentData.AgentID, Is.EqualTo(_client.Self.AgentID));
            Assert.That(parsed.AgentData.SessionID, Is.EqualTo(_client.Self.SessionID));
            Assert.That(parsed.AgentData.ActionMode, Is.EqualTo((byte)GameControlMode.Flycam));
            Assert.That(Array.ConvertAll(parsed.Axes, a => a.Value), Is.EqualTo(state.Axes));
            Assert.That(Array.ConvertAll(parsed.ModeAxes, a => a.Value), Is.EqualTo(state.ModeAxes));
            Assert.That(parsed.Buttons, Has.Length.EqualTo(1));
            Assert.That(parsed.Buttons[0].Flags, Is.EqualTo((uint)state.Buttons));
            Assert.That(parsed.ModeButtons, Has.Length.EqualTo(1));
            Assert.That(parsed.ModeButtons[0].Flags, Is.EqualTo((uint)GameControlButtons.RightStick));
        }

        [Test]
        public void BuildPacket_TruncatesExcessAxes()
        {
            var state = new GameControlState
            {
                Axes = new short[GameControlState.MaxAxes + 3],
                ModeAxes = new short[GameControlState.MaxModeAxes + 3]
            };

            var packet = _client.Self.BuildGameControlDataPacket(state);

            Assert.That(packet.Axes, Has.Length.EqualTo(GameControlState.MaxAxes));
            Assert.That(packet.ModeAxes, Has.Length.EqualTo(GameControlState.MaxModeAxes));
        }

        [Test]
        public void BuildPacket_NoButtonsPressed_OmitsButtonBlocks()
        {
            var parsed = RoundTrip(_client.Self.BuildGameControlDataPacket(new GameControlState()));

            Assert.That(parsed.Axes, Is.Empty);
            Assert.That(parsed.Buttons, Is.Empty);
            Assert.That(parsed.ModeAxes, Is.Empty);
            Assert.That(parsed.ModeButtons, Is.Empty);
        }

        [Test]
        public void BuildPacket_SequenceIncrementsAndWraps()
        {
            var state = new GameControlState();
            byte first = _client.Self.BuildGameControlDataPacket(state).AgentData.Packet;
            byte second = _client.Self.BuildGameControlDataPacket(state).AgentData.Packet;
            Assert.That(second, Is.EqualTo(unchecked((byte)(first + 1))));

            byte last = second;
            for (int i = 0; i < 256; i++)
            {
                last = _client.Self.BuildGameControlDataPacket(state).AgentData.Packet;
            }
            Assert.That(last, Is.EqualTo(second));
        }

        [Test]
        public void BuildPacket_IsUnreliableAndZerocoded()
        {
            var packet = _client.Self.BuildGameControlDataPacket(new GameControlState());

            Assert.That(packet.Header.Reliable, Is.False);
            Assert.That(packet.Header.Zerocoded, Is.True);
            Assert.That(packet.Header.Frequency, Is.EqualTo(PacketFrequency.High));
        }

        [Test]
        public void SendGameControlData_NullState_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _client.Self.SendGameControlData(null!));
        }
    }
}

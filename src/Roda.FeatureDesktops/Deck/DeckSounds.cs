// Roda addition (26 Dec 2026, 4349B). Licensed under the Apache License 2.0. The deck's own noises, made here from
// numbers, so no sound file of anyone's is carried: a key going down, and a tape or a disc going in.
#if !RODAPE
using System;
using System.IO;
using System.Media;
using System.Text;

namespace Roda.FeatureDesktops.Deck
{
    internal static class DeckSounds
    {
        private const int Rate = 22050;
        private static SoundPlayer _key, _insert;

        public static void Key() => Play(ref _key, () => Knock((0, 0.035, 900, 0.5)));

        public static void Insert() => Play(ref _insert, () => Knock((0, 0.06, 240, 0.8), (0.11, 0.09, 130, 1)));

        private static void Play(ref SoundPlayer player, Func<byte[]> make)
        {
            player ??= new SoundPlayer(new MemoryStream(make()));
            player.Stream.Position = 0;
            player.Play();
        }

        /// <summary>A mono 16-bit WAV of one or more knocks: a low tone and noise, both dying away fast.</summary>
        internal static byte[] Knock(params (double At, double Length, double Pitch, double Loud)[] knocks)
        {
            double total = 0;
            foreach (var k in knocks) total = Math.Max(total, k.At + k.Length);
            var samples = new double[(int)(total * Rate)];
            var noise = new Random(1);
            foreach (var k in knocks)
                for (int i = (int)(k.At * Rate), n = 0; i < samples.Length && n < k.Length * Rate; i++, n++)
                {
                    double t = n / (double)Rate, fade = Math.Exp(-6 * t / k.Length);
                    samples[i] += k.Loud * fade * (0.6 * Math.Sin(2 * Math.PI * k.Pitch * t) + 0.4 * (noise.NextDouble() * 2 - 1));
                }

            var bytes = new MemoryStream();
            using (var w = new BinaryWriter(bytes, Encoding.ASCII, leaveOpen: true))
            {
                int data = samples.Length * 2;
                w.Write(Encoding.ASCII.GetBytes("RIFF"));
                w.Write(36 + data);
                w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16);
                w.Write((short)1);
                w.Write((short)1);
                w.Write(Rate);
                w.Write(Rate * 2);
                w.Write((short)2);
                w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data"));
                w.Write(data);
                foreach (double s in samples) w.Write((short)(Math.Clamp(s, -1, 1) * 9000));
            }
            return bytes.ToArray();
        }
    }
}
#endif

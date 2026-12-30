using System;
using System.Linq;
using NUnit.Framework;
using Tidewall.Game;
using UnityEngine;

namespace Tidewall.Rules.Tests
{
    public class SoundTests
    {
        /// <summary>A filter that runs away makes endless crackle, so every sound is checked for broken samples and for level.</summary>
        [Test]
        public void EverySoundIsCleanAndNotTooLoud()
        {
            foreach (Sound sound in Enum.GetValues(typeof(Sound))) Check(sound.ToString(), Synth.Make(sound), 2);
            for (var i = 0; i < 3; i++) Check("Music " + i, Synth.Music(i), 1.3f);
            Check("Sea", Synth.Sea(), 1);
        }

        private static void Check(string name, AudioClip clip, float loudest)
        {
            var data = new float[clip.samples];
            clip.GetData(data, 0);
            UnityEngine.Object.DestroyImmediate(clip);
            Assert.That(data.Count(x => float.IsNaN(x) || float.IsInfinity(x)), Is.Zero, name + " has broken samples");
            Assert.That(data.Max(x => Mathf.Abs(x)), Is.InRange(0.01f, loudest), name + " is silent or too loud");
        }
    }
}

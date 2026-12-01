mergeInto(LibraryManager.library, {
  // Share Unity's context and its user-gesture unlock / browser suspension.
  // Mixing uses standard native Web Audio nodes, independent of game frames.
  $RushEngineAudio__deps: ['$WEBAudio'],
  $RushEngineAudio: {
    nextId: 1,
    engines: {},
    clips: {},
    ramp: function(param, target, time, smoothing) {
      param.setTargetAtTime(target, time, smoothing);
    },
    stop: function(engine) {
      var now = engine.context.currentTime;
      for (var i = 0; i < engine.loops.length; i++) {
        var loop = engine.loops[i];
        if (!loop.voice) continue;
        RushEngineAudio.ramp(loop.gain.gain, 0, now, 0.005);
        loop.voice.stop(now + 0.04);
        loop.voice = null; loop.gain = null;
      }
    }
  },

  RushEngine_Create__deps: ['$RushEngineAudio'],
  RushEngine_Create: function() {
    var context = WEBAudio.audioContext;
    if (!context) return 0;
    var id = RushEngineAudio.nextId++;
    RushEngineAudio.engines[id] = {context: context, loops: []};
    return id;
  },

  RushEngine_AddLoop__deps: ['$RushEngineAudio'],
  RushEngine_AddLoop: function(id, clipId, data, frames, channels, rate, cycles) {
    var engine = RushEngineAudio.engines[id];
    if (!engine) return;
    var clip = RushEngineAudio.clips[clipId];
    if (!clip) {
      var buffer = engine.context.createBuffer(channels, frames, rate);
      var start = data >> 2;
      for (var channel = 0; channel < channels; channel++) {
        var output = buffer.getChannelData(channel);
        for (var frame = 0; frame < frames; frame++)
          output[frame] = HEAPF32[start + frame * channels + channel];
      }
      clip = RushEngineAudio.clips[clipId] = {buffer: buffer, references: 0};
    }
    clip.references++;
    engine.loops.push({clipId: clipId, buffer: clip.buffer,
      frequency: cycles / clip.buffer.duration, voice: null, gain: null});
  },

  RushEngine_Update__deps: ['$RushEngineAudio'],
  RushEngine_Update: function(id, frequency, volume) {
    var engine = RushEngineAudio.engines[id];
    if (!engine || engine.loops.length < 2) return;
    var context = engine.context, now = context.currentTime;
    var loops = engine.loops, lower = 0;
    while (lower < loops.length - 2 && frequency > loops[lower + 1].frequency) lower++;
    var blend = Math.max(0, Math.min(1, (frequency - loops[lower].frequency) /
      (loops[lower + 1].frequency - loops[lower].frequency)));
    // Silent neighbours keep advancing. All voices start at phase zero at the
    // same audio time and follow the same frequency curve, with smooth ramps.
    var startTime = now + 0.01;
    for (var i = 0; i < loops.length; i++) {
      var loop = loops[i], pitch = frequency / loop.frequency;
      var gainTime = loop.voice ? now : startTime;
      if (!loop.voice) {
        var voice = context.createBufferSource(), gain = context.createGain();
        voice.buffer = loop.buffer; voice.loop = true;
        voice.playbackRate.value = pitch; gain.gain.value = 0;
        voice.connect(gain); gain.connect(context.destination);
        voice.onended = (function(node, output) { return function() {
          node.disconnect(); output.disconnect();
        }; })(voice, gain);
        voice.start(startTime);
        loop.voice = voice; loop.gain = gain;
      }
      var weight = i === lower ? 1 - blend : i === lower + 1 ? blend : 0;
      RushEngineAudio.ramp(loop.voice.playbackRate, pitch, now, 0.015);
      RushEngineAudio.ramp(loop.gain.gain, weight * volume, gainTime, 0.015);
    }
  },

  RushEngine_Stop__deps: ['$RushEngineAudio'],
  RushEngine_Stop: function(id) {
    var engine = RushEngineAudio.engines[id];
    if (engine) RushEngineAudio.stop(engine);
  },

  RushEngine_Destroy__deps: ['$RushEngineAudio'],
  RushEngine_Destroy: function(id) {
    var engine = RushEngineAudio.engines[id];
    if (!engine) return;
    RushEngineAudio.stop(engine);
    for (var i = 0; i < engine.loops.length; i++) {
      var clipId = engine.loops[i].clipId, clip = RushEngineAudio.clips[clipId];
      if (--clip.references === 0) delete RushEngineAudio.clips[clipId];
    }
    delete RushEngineAudio.engines[id];
  }
});

These are archived source renders from the previous V10 sound set. They are no longer used by the game.

The current EngineSound component uses each car's own Assets/Car/<car>/EngineSounds recordings.
ArtSource/prepare_engine_sounds.py creates seamless stereo copies in EngineSounds/Loops,
without changing the originals. Preparation metadata is in ArtSource/engine_sound_loops.json.

Playback blends from idle to max using Car.MotorSpeedFraction. The Car Inspector
contains Max Motor Speed and Max Reverse Motor Speed; there is no gearbox or RPM mapping.
Audio does not change motor torque, acceleration, braking, or physics.

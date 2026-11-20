# Python Scripting 7.0.1 / Unity 6 compatibility fix

The imported VoiceGPT tool requires Unity's Python Scripting package. Its legacy custom `TwoPaneSplitView` used `IUxmlAttributes`, which failed to compile in this Unity 6000.6.4f1 project.

Embedded `com.unity.scripting.python` under Packages, preserving the original version and its license. On Unity 6 the control now uses `[UxmlElement]` and `[UxmlAttribute]` properties; the old factory and traits remain behind a conditional for earlier editors. The four original UXML attributes and the custom splitter implementation remain available.

Verified in Unity: project C# compiled, Python initialized, and `pythonconsole_uxml.uxml` cloned successfully with one registered custom splitter. The package lock identifies the package source as `embedded`, so regenerating PackageCache will not erase the change.

Unity's migration reference: https://docs.unity.com/en-us/engine/7000.0/manual/uitoolkits/uielements/uie-migration-guides/migrate-custom-control

Separate pre-existing Blender, avatar-rig, and missing nested weapon-prefab import errors were reported during full asset import. They are unrelated to the resolved UXML compiler error.

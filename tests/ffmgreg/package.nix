{
  pname = "ffmgreg";
  description = "An audio/video antiplexer";
  repository = "https://github.com/ArchercatNEO/ffmgreg";
  version = "1.0.0";

  features = [
    "x86-asm"
    "dav4d"
    "z264"
  ];

  dependencies = {
    dav1d = {
      version = "^1.0.0";
      optionals = [
        "dav4d"
      ];
      features = {
        x86-asm = [
          "x86-asm"
        ];
      };
    };
    x264 = {
      version = "^1.1.0";
      optionals = [
        "z264"
      ];
      features = {
        x86-asm = [
          "x86-asm"
        ];
      };
    };
  };
}
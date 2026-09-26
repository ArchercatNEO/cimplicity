{
  pname = "ffmpreg";
  version = "1.0.0";

  features = [
    "dav1d"
  ];

  dependencies = {
    dav1d = "1.5.3";
    x264 = {
      version = "1.0.0";
      features = [
        "predictive"
      ];
    };
  };
}
CREATE TABLE Authors (
    UserID integer PRIMARY KEY,
    Username varchar(64),
    PasswordHash char(44),
    PasswordSalt char(44)
);

CREATE TABLE Packages (
    PackageID integer PRIMARY KEY,
    UserID int,
    PackageName varchar(64),
    PackageDescription text,
    Url varchar(256)
);

CREATE TABLE PackageVersions (
    PackageVersionID integer PRIMARY KEY,
    PackageID int,
    Version varchar(32),
    Hash char(44)
);

CREATE TABLE PackageFeatures (
    PackageFeatureID integer PRIMARY KEY,
    PackageVersionID int,
    FeatureName varchar(32)
);

CREATE TABLE PackageDependencies (
    PackagePairID INTEGER PRIMARY KEY,
    PackageVersionID INT,
    DependencyVersionID INT
);

CREATE TABLE PackageDependencyOptionals (
    PackagePairID INT,
    FeatureID INT
);

CREATE TABLE PackageDependencyFeatures (
    PackagePairID INT,
    DependencyFeatureID INT,
    PackageFeatureID INT
);
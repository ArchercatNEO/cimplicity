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
    Revision VARCHAR(32),
    Hash char(44)
);

CREATE TABLE PackageFeatures (
    PackageFeatureID integer PRIMARY KEY,
    PackageVersionID int,
    FeatureName varchar(32)
);

CREATE TABLE PackageDependenciesV2 (
    DependencyPairID INTEGER PRIMARY KEY,
    PackageVersionID INT,
    DependencyID INT,
    DependencyVersions VARCHAR(16),
);

CREATE TABLE PackageDependencyOptionalsV2 (
    DependencyOptionalID INTEGER PRIMARY KEY,
    DependencyPairID INT,
    PackageFeatureID INT,
);

CREATE TABLE PackageDependencyFeaturesV2 (
    DependencyFeatureID INTEGER PRIMARY KEY,
    DependencyPairID INT,
    DependencyFeatureName VARCHAR(32),
);

CREATE TABLE PackageDependencyFeatureOptionalsV2 (
    FeatureOptionalID INTEGER PRIMARY KEY,
    DependencyFeatureID INT,
    PackageFeatureID INT,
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
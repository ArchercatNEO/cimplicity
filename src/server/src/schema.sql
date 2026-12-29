CREATE TABLE Authors (
    UserID INTEGER PRIMARY KEY,
    Username VARCHAR(64),
    PasswordHash CHAR(44),
    PasswordSalt CHAR(44)
);

CREATE TABLE Packages (
    PackageID INTEGER PRIMARY KEY,
    UserID INT,
    PackageName VARCHAR(64),
    PackageDescription TEXT,
    Url VARCHAR(256)
);

CREATE TABLE PackageVersions (
    PackageVersionID INTEGER PRIMARY KEY,
    PackageID INT,
    Version VARCHAR(32),
    Revision VARCHAR(32),
    Hash CHAR(44)
);

CREATE TABLE PackageFeatures (
    PackageFeatureID INTEGER PRIMARY KEY,
    PackageVersionID INT,
    FeatureName VARCHAR(32)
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
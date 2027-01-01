// Copyright © 2020 The CefSharp Authors. All rights reserved.
//
// Use of this source code is governed by a BSD-style license that can be found in the LICENSE file.

using System;
using CefSharp.Internals;
using Xunit;

namespace CefSharp.Test.Framework
{
    public class PathCheckTests
    {
        [Fact]
        public void IsPathAbsoluteValid()
        {
            Assert.True(PathCheck.IsAbsolute(@"C:\foo1"));
            Assert.True(PathCheck.IsAbsolute(@"c:\"));
            Assert.True(PathCheck.IsAbsolute(@"C:\foo2"));
            Assert.True(PathCheck.IsAbsolute(@"C:\foo2\"));
            Assert.True(PathCheck.IsAbsolute(@"c:/"));
            Assert.True(PathCheck.IsAbsolute(@"C:/foo1"));
            Assert.True(PathCheck.IsAbsolute(@"c:\"));
            Assert.True(PathCheck.IsAbsolute(@"C:/foo2"));
            Assert.True(PathCheck.IsAbsolute(@"C:\Users\appveyor\AppData\Local\CefSharp\Tests\Cache"));

        }

        [Fact]
        public void IsPathAbsoluteInValid()
        {
            Assert.False(PathCheck.IsAbsolute(@"\"));
            Assert.False(PathCheck.IsAbsolute(@"/"));
            Assert.False(PathCheck.IsAbsolute(@"C:"));
            Assert.False(PathCheck.IsAbsolute(@"."));
            Assert.False(PathCheck.IsAbsolute(@".."));
            Assert.False(PathCheck.IsAbsolute(@"cache"));
            Assert.False(PathCheck.IsAbsolute(@"cache\"));
        }

        [Fact]
        public void AssertPathAbsoluteInValid()
        {
            Assert.Throws<Exception>(() => PathCheck.AssertAbsolute(@"\", "Path"));
            Assert.Throws<Exception>(() => PathCheck.AssertAbsolute(@"c:foo", "Path"));
            Assert.Throws<Exception>(() => PathCheck.AssertAbsolute(@"cache", "Path"));
            Assert.Throws<Exception>(() => PathCheck.AssertAbsolute(@"locales\", "Path"));
        }

        [Fact]
        public void AssertCachePathIsDirectChildOfRootAllowsRootAndChild()
        {
            PathCheck.AssertCachePathIsDirectChildOfRoot(@"C:\Data", @"C:\Data", "CachePath");
            PathCheck.AssertCachePathIsDirectChildOfRoot(@"C:\Data\", @"C:\Data", "CachePath");
            PathCheck.AssertCachePathIsDirectChildOfRoot(@"C:\Data\Cache", @"C:\Data", "CachePath");
            PathCheck.AssertCachePathIsDirectChildOfRoot(@"C:\Data\Cache\", @"C:\Data\", "CachePath");
            PathCheck.AssertCachePathIsDirectChildOfRoot(@"C:\Other", "", "CachePath");
            PathCheck.AssertCachePathIsDirectChildOfRoot("", @"C:\Data", "CachePath");
        }

        [Fact]
        public void AssertCachePathIsDirectChildOfRootRejectsOtherPaths()
        {
            Assert.Throws<ArgumentException>(() =>
                PathCheck.AssertCachePathIsDirectChildOfRoot(@"C:\Other\Cache", @"C:\Data", "CachePath"));
            Assert.Throws<ArgumentException>(() =>
                PathCheck.AssertCachePathIsDirectChildOfRoot(@"C:\Data\Profiles\Cache", @"C:\Data", "CachePath"));
            Assert.Throws<ArgumentException>(() =>
                PathCheck.AssertCachePathIsDirectChildOfRoot(@"C:\Data\..\Other\Cache", @"C:\Data", "CachePath"));
        }
    }
}

# Issue

The protobuf export can fail with an `ArgumentNullException` when a time tracking
entry contains a null category, topic, or description.

Export null string values as empty strings in protobuf, while leaving the JSON
export unchanged. Add regression tests covering null values and successful
exports of both formats.
